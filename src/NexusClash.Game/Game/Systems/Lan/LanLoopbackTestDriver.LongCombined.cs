using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using NexusClash.App;
using NexusClash.Match;
using NexusClash.Simulation;
using NexusClash.Simulation.Buildings;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Goods;
using NexusClash.Simulation.Matches;
using NexusClash.Simulation.Orders;
using NexusClash.Simulation.Roads;
using NexusClash.Simulation.Views;
using NexusClash.Ui.Screens.Title;
using NexusClash.World;

namespace NexusClash.Systems.Lan;

/// <summary>
/// The "long-combined" two-process scenario, on ground cleared for it. The Guest lays a road between its HQ and a Depot and draws a line along it, which a
/// Cart serves. Its Worker then cuts a road of the Host's, and its raider robs the Host's Depot there and brings home what it took. At last the
/// Host stages a town for the Guest and measures what the Guest is sent, against <see cref="GuestBudget"/>.
/// </summary>
public sealed partial class LanLoopbackTestDriver
{
    /// <summary>The most a Guest may be sent in a second at normal speed, in bytes: 1 MiB, some 8 Mbit.</summary>
    private const int GuestBudget = 1024 * 1024;

    private const float TownSeconds = 10f;
    private const int TownBuildings = 24;

    private static readonly DefinitionId _longCombined = new("long_combined");
    private static readonly DefinitionId _depot = new("depot");
    private static readonly DefinitionId _tools = new("tools");
    private static readonly DefinitionId _raider = new("combat_robot");

    private EntityId _digger;
    private string _town = string.Empty;
    private long _townBytes;
    private int _townSnapshots;
    private int _townSnapshotsBefore;

    /// <summary>Ground the Guest's Side uses, from its HQ towards the middle of the Map.</summary>
    private static Vector3 AtGuest(MatchController match, float x, float z)
    {
        Vector3 hq = match.OrangeHq!.GlobalPosition;
        return hq + new Vector3(hq.X < 0f ? x : -x, 0f, hq.Z < 0f ? z : -z);
    }

    /// <summary>Fells the trees where something is to be staged for the Guest: they would stand in the buildings and hide what it is to see.</summary>
    private static void ClearGuestGround(MatchController match) => MatchStaging.ClearGround(match, AtGuest(match, 18f, 18f), 28f);

    private static (int X, int Z) CellAt(MatchController match, Vector3 at)
    {
        BuildGrid.For(match.StartSettings()).TryCellAt(at.ToNumerics(), out int x, out int z);
        return (x, z);
    }

    private MatchController? RunningLongCombined() =>
        (GetTree()?.CurrentScene as NavSceneRoot)?.Arena?.MatchController is { IsInitialized: true, LastView: not null, OrangeHq: not null } match && LanSession.From(this) is { IsGameplayReady: true } ? match : null;

    /// <summary>Host: opens Match setup for a LAN match of Long Combined, on a Map without Clusters and Obstacles so that none stands where something is to go. Each Side plays the next of <paramref name="factions"/>, if any are named.</summary>
    private void HostLongCombined(TitleScreenController title, params DefinitionId[] factions) => HostLongCombinedIn(title, MatchSettings.ForestWorld, factions);

    /// <summary>The same on another world.</summary>
    private void HostLongCombinedIn(TitleScreenController title, DefinitionId world, params DefinitionId[] factions)
    {
        title.EnsureTitleUi();
        OpenLanMatchSetup(title);

        // Match setup doesn't offer Long Combined yet.
        MatchSettings settings = PresetLibrary.BuiltIn.ApplyMode(title.MatchSetup.Settings, _longCombined) with { Environment = world };
        settings = factions.Length > 0 ? settings with { Factions = [.. factions] } : settings;
        title.MatchSetup.PlayUnlisted(settings with { Map = settings.Fit(settings.Map) with { Clusters = [], StarterClustersPerSide = 0, ObstacleDensity = 0 } });
    }

    private void TickLongCombinedHost()
    {
        TitleScreenController? title = FindInCurrentScene<TitleScreenController>();
        if (_step == 0 && title != null)
        {
            HostLongCombined(title);
            AdvanceStep(1);
        }
        else if (_step == 1 && !TryStartFromMatchSetup() && RunningLongCombined() is { } match)
        {
            StageColonies(match);
            AdvanceStep(2);
        }
        else if (_step == 2 && RunningLongCombined() is { Simulation: { } simulation } raided
            && simulation.Buildings.Any(building => building.Side == SideId.Orange
                && simulation.Goods.Available(SideId.Orange, new GoodsContext(building.Id, building.Position) { Reach = GoodsReach.Building }, _tools) > 0))
        {
            GD.Print("[LanLoopback:Host] The Guest's raider brought its loot home. Staging a town for the Guest.");
            StageTown(raided);
            _town = $"{simulation.Buildings.Count(building => building.Side == SideId.Orange)} buildings and {simulation.Units.Count(unit => unit.Side == SideId.Orange)} Units";
            AdvanceStep(3);
        }
        else if (_step == 3 && _stepElapsed > 1f && RunningLongCombined()?.LanSync is { } begun)
        {
            _townSnapshotsBefore = begun.SnapshotsSent;
            AdvanceStep(4);
        }
        else if (_step == 4 && RunningLongCombined()?.LanSync is { } sent)
        {
            // One Guest, so every snapshot that went out was for it.
            if (sent.SnapshotsSent - _townSnapshotsBefore > _townSnapshots)
            {
                _townSnapshots = sent.SnapshotsSent - _townSnapshotsBefore;
                _townBytes += sent.LastSnapshotBytes;
            }

            if (_stepElapsed >= TownSeconds)
            {
                AdvanceStep(5);
            }
        }
        else if (_step == 5 && _stepElapsed > 5f)
        {
            // A Host whose frames are slow puts several ticks into one snapshot, so what counts is a snapshot for every tick.
            long aTick = _townBytes / Math.Max(1, _townSnapshots);
            long aSecond = aTick * TickRate.TicksPerSecond;
            string traffic = $"{aTick / 1024.0:0.0} KiB a snapshot, {aSecond / 1024} KiB a second of the {GuestBudget / 1024} allowed";
            if (_townSnapshots < TownSeconds || aSecond > GuestBudget)
            {
                Fail($"The Guest's town took {traffic}, in {_townSnapshots} snapshots.");
                return;
            }

            Pass($"Host played Long Combined with a line, a cut road and a raid of the Guest's; its town of {_town} took {traffic}.");
        }
    }

    /// <summary>A Depot, a Cart and people for the Guest, and near them a Depot of the Host's with a road past it.</summary>
    private static void StageColonies(MatchController match)
    {
        EntityId home = match.OrangeHq!.Id;
        ClearGuestGround(match);
        MatchStaging.AddGoods(match, home, StoreRole.Depot, [new GoodAmount(new DefinitionId("planks"), 100), new GoodAmount(new DefinitionId("bricks"), 60)]);
        MatchStaging.AddFinished(match, SideId.Orange, _depot, AtGuest(match, 20f, 0f));
        MatchStaging.AddCart(match, SideId.Orange, home);
        for (int i = 0; i < 4; i++)
        {
            MatchStaging.SpawnUnit(match, SideId.Orange, _worker, AtGuest(match, 6f + i, 5f));
        }

        EntityId robbed = MatchStaging.AddFinished(match, SideId.Cyan, _depot, AtGuest(match, 34f, 8f));
        MatchStaging.AddGoods(match, robbed, StoreRole.Depot, [new GoodAmount(_tools, 60)]);
        (int x, int z) = CellAt(match, AtGuest(match, 30f, 12f));
        MatchStaging.AddRoad(match, RoadKind.Dirt, (x - 4, z), (x + 4, z));

        MatchStaging.SpawnUnit(match, SideId.Orange, _raider, AtGuest(match, 27f, 7f));
        match.Submit(MatchOrder.SetHaulers(SideId.Cyan, robbed, 0));
        GD.Print("[LanLoopback:Host] Staged a Depot and a Cart for the Guest, and a Depot and a road to raid.");
    }

    /// <summary>What a town of the Guest's looks like on the wire: buildings with full trays, people, Carts on lines, and streets.</summary>
    private static void StageTown(MatchController match)
    {
        string[] buildings = ["sawmill", "metal_factory", "toolmaker", "parts_workshop", "glassworks", "brickworks", "depot", "generator"];
        List<EntityId> depots = [match.OrangeHq!.Id];
        for (int i = 0; i < TownBuildings; i++)
        {
            DefinitionId kind = new(buildings[i % buildings.Length]);
            EntityId added = MatchStaging.AddFinished(match, SideId.Orange, kind, AtGuest(match, i % 6 * 7f, 18f + (i / 6 * 7f)));
            if (kind == _depot)
            {
                depots.Add(added);
                MatchStaging.AddGoods(match, added, StoreRole.Depot, [new GoodAmount(new DefinitionId("metal"), 60), new GoodAmount(new DefinitionId("bricks"), 60), new GoodAmount(new DefinitionId("planks"), 40)]);
            }
        }

        for (int row = 0; row < 4; row++)
        {
            float z = 14.5f + (row * 7f);
            MatchStaging.AddRoad(match, RoadKind.Dirt, CellAt(match, AtGuest(match, 0f, z)), CellAt(match, AtGuest(match, 38f, z)));
        }

        for (int i = 0; i < 32; i++)
        {
            MatchStaging.SpawnUnit(match, SideId.Orange, _worker, AtGuest(match, 2f + (i % 16), 8f + (i / 16)));
        }

        for (int i = 1; i <= 3; i++)
        {
            MatchStaging.AddLine(match, SideId.Orange, depots[i % depots.Count], depots[0], new DefinitionId("planks"), new DefinitionId("bricks"), 2);
            MatchStaging.AddCart(match, SideId.Orange, depots[i % depots.Count]);
        }

        MatchStaging.AddCart(match, SideId.Orange, depots[0]);
        MatchStaging.AddCart(match, SideId.Orange, depots[0]);
    }

    private void TickLongCombinedGuest()
    {
        if (_step == 0)
        {
            JoinHostFromTitle();
            return;
        }

        if (RunningLongCombined() is not { LanSync.SnapshotsReceived: > 0 } match || match.LastView is not { Roads: { } roads, Carts: { } carts } view)
        {
            return;
        }

        const SideId own = SideId.Orange;
        BuildingView? depot = view.Buildings.FirstOrDefault(building => building.Side == own && building.Definition == _depot);
        BuildingView? target = view.Buildings.FirstOrDefault(building => building.Side == SideId.Cyan && building.Definition == _depot);
        UnitView? raider = view.Units.FirstOrDefault(unit => unit.Side == own && unit.Definition == _raider);
        Vector3 road = AtGuest(match, 30f, 12f);
        (int X, int Z) cut = CellAt(match, road);
        if (_step == 1 && depot != null && target != null && raider != null)
        {
            match.Submit(MatchOrder.PlaceRoad(own, RoadKind.Dirt, CellAt(match, AtGuest(match, 3f, 3f)), CellAt(match, AtGuest(match, 20f, 3f))), Expect("lay a road"));
            match.Submit(MatchOrder.DrawLine(own, match.OrangeHq!.Id, depot.Id, new DefinitionId("planks")), Expect("draw a line"));
            AdvanceStep(2);
        }
        else if (_step == 2 && carts.Lines.Any(line => line.Delivered + line.LastDelivered > 0))
        {
            GD.Print("[LanLoopback:Guest] A Cart brought Planks along the line. Sending a Worker to cut the Host's road.");
            _digger = view.Units.Where(unit => unit.Side == own && unit.Definition == _worker).OrderBy(unit => unit.Position.ToGodot().DistanceTo(road)).First().Id;
            match.Submit(MatchOrder.GroupMove(MatchOrderKind.Move, own, [_digger], road.ToNumerics(), -1f, 0f), Expect("send a Worker to the road"));
            AdvanceStep(3);
        }
        else if (_step == 3 && view.Units.FirstOrDefault(unit => unit.Id == _digger)?.Position.ToGodot().DistanceTo(road) < 4f)
        {
            if (roads.At(cut.X, cut.Z).Kind != RoadKind.Dirt)
            {
                Fail("The Guest doesn't see the Host's road.");
                return;
            }

            match.Submit(MatchOrder.TearUpRoad(own, cut, cut, units: [_digger]), Expect("cut a road"));
            AdvanceStep(4);
        }
        else if (_step == 4 && roads.At(cut.X, cut.Z).Kind == RoadKind.None)
        {
            GD.Print("[LanLoopback:Guest] The road is cut. Robbing the Host's Depot.");
            match.Submit(MatchOrder.ForUnits(MatchOrderKind.Steal, own, [raider!.Id], target!.Id), Expect("rob a Depot"));
            AdvanceStep(5);
        }
        else if (_step == 5 && raider?.Load is GoodAmount loot && loot.Good == _tools)
        {
            GD.Print($"[LanLoopback:Guest] The raider carries {loot.Amount} Tools off.");
            AdvanceStep(6);
        }
        else if (_step == 6 && view.Buildings.Count(building => building.Side == own) >= TownBuildings)
        {
            AdvanceStep(7);
        }
        else if (_step == 7 && _stepElapsed > TownSeconds + 2f)
        {
            Pass($"Guest laid a road, had a line served, cut the Host's road, robbed its Depot and saw its own town with {carts.Carts.Count} Carts.");
        }

        Action<OrderOutcome> Expect(string what) => outcome =>
        {
            if (!outcome.Succeeded)
            {
                Fail($"The Guest could not {what}: {outcome.Rejection}.");
            }
        };
    }
}
