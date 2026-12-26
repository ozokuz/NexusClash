using System;
using System.Linq;
using Godot;
using NexusClash.Match;
using NexusClash.Simulation;
using NexusClash.Simulation.Buildings;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Goods;
using NexusClash.Simulation.MapGeneration;
using NexusClash.Simulation.Matches;
using NexusClash.Simulation.Orders;
using NexusClash.World;

namespace NexusClash.Tools;

/// <summary>Stages the rest of what Industry and Logistics teach, at work in a match: the furnace with a Master's workshop and a copy, a balloon over an open trench, and a hoist at a Cliff.</summary>
internal static class WorksStaging
{
    public const string ShotPrefix = "hud_long_works";
    public const string FurnaceShot = "hud_long_works_furnace";
    public const string BalloonShot = "hud_long_works_balloon";
    public const string FlowShot = "hud_long_works_flow";
    public const string HoistShot = "hud_long_works_hoist";

    private static readonly DefinitionId _wood = new("wood");
    private static readonly DefinitionId _hoist = new("cliff_hoist");

    /// <summary>Has the next match scene play Long Combined on open ground, for a hoist with Cliffs in it.</summary>
    public static void ChooseMatch(string shotId) => LongCombinedStaging.Play(LongCombinedStaging.SettingsFor(onMineralPlanet: false), map => shotId == HoistShot
        ? LongCombinedStaging.WithoutDeposits(map) with { ElevationLevels = 1, ElevationCoverage = 50 }
        : LongCombinedStaging.WithoutDeposits(map));

    public static Vector3 Stage(ArenaBuildResult arena, string shotId)
    {
        MatchController match = arena.MatchController;
        MatchStaging.SetTier(match, SideId.Cyan, 3);
        Learn(match, "swing_crews", "blasting_powder", shotId == FurnaceShot ? "master_works" : "cliff_hoists", "cargo_balloons", "buried_pipes", "everburning_furnace");
        return shotId switch
        {
            FurnaceShot => StageFurnace(arena),
            HoistShot => StageHoist(arena),
            _ => StageBalloon(arena),
        };
    }

    public static void Settle(NavSceneRoot nav, string shotId) => nav.Hud!.Flow.IsKept = shotId == FlowShot;

    private static void Learn(MatchController match, params string[] technologies) => match.Simulation!.StageTechnologies(SideId.Cyan, [.. technologies.Select(id => new DefinitionId(id))]);

    /// <summary>The place <paramref name="x"/> and <paramref name="z"/> metres into the Map from the player's HQ.</summary>
    private static Vector3 At(ArenaBuildResult arena, float x, float z) => arena.PlayerHq.GlobalPosition + (LongCombinedStaging.InwardFromHq(arena) * new Vector3(x, 0f, z));

    private static Vector3 StageFurnace(ArenaBuildResult arena)
    {
        MatchController match = arena.MatchController;
        EntityId furnace = MatchStaging.AddFinished(match, SideId.Cyan, new DefinitionId("everburning_furnace"), At(arena, 14f, 6f));
        foreach (string good in new[] { "coal", "ore", "stone" })
        {
            MatchStaging.AddGoods(match, furnace, StoreRole.InTray, [new GoodAmount(new DefinitionId(good), 12)]);
        }

        EntityId masters = MatchStaging.AddFinished(match, SideId.Cyan, new DefinitionId("sawmill"), At(arena, 7f, 12f));
        MatchStaging.AddGoods(match, masters, StoreRole.InTray, [new GoodAmount(_wood, 10)]);
        Give(match, MatchOrder.NameMaster(SideId.Cyan, masters, true));
        MatchStaging.AddFinished(match, SideId.Cyan, new DefinitionId("pylon"), At(arena, 7f, 7f));
        MatchStaging.AddFinished(match, SideId.Cyan, new DefinitionId("powder_charge"), At(arena, 21f, 12f));
        match.RunTicks(20 * TickRate.TicksPerSecond);
        Select(arena, masters);
        return At(arena, 12f, 9f);
    }

    /// <summary>A balloon with Wood above the ways of the haulers, and the trench of a pipe between the HQ and a second Depot.</summary>
    private static Vector3 StageBalloon(ArenaBuildResult arena)
    {
        MatchController match = arena.MatchController;
        EntityId near = Finish(match, "balloon_mast", At(arena, 7f, 7f));
        Finish(match, "balloon_mast", At(arena, 25f, 10f));
        MatchStaging.AddFinished(match, SideId.Cyan, new DefinitionId("sawmill"), At(arena, 25f, 15f));
        EntityId depot = MatchStaging.AddFinished(match, SideId.Cyan, new DefinitionId("depot"), At(arena, 20f, 0f));
        MatchStaging.AddGoods(match, match.PlayerHq!.Id, StoreRole.Depot, [new GoodAmount(_wood, 90)]);
        Give(match, MatchOrder.StockShelf(SideId.Cyan, near, _wood, true));
        match.RunTicks(1);
        MatchStaging.AddGoods(match, near, StoreRole.Shelf, [new GoodAmount(_wood, 16)]);
        Finish(match, "pipe_end", BesideWall(match, match.PlayerHq.Id, arena));
        Finish(match, "pipe_end", BesideWall(match, depot, arena));
        match.RunTicks(1);
        RunUntil(match, () => match.LastView!.Links.Any(link => link is { InAir: not null, Load: not null, Share: > 0.45f and < 0.6f }), 90);
        Select(arena, near);
        return At(arena, 15f, 6f);
    }

    /// <summary>A hoist at the Cliff nearest the HQ, half way down with Wood for the Depot below.</summary>
    private static Vector3 StageHoist(ArenaBuildResult arena)
    {
        MatchController match = arena.MatchController;
        (System.Numerics.Vector3 place, BuildRotation rotation) = NearestSite(match, arena.PlayerHq.GlobalPosition);
        EntityId crane = match.Simulation!.AddBuilding(SideId.Cyan, _hoist, place, rotation);
        match.RedrawStaged();
        Vector3 top = place.ToGodot();
        Vector3 foot = match.LastView!.Links.Single().To.ToGodot();
        Vector3 away = (top - foot) with { Y = 0f };
        EntityId above = MatchStaging.AddFinished(match, SideId.Cyan, new DefinitionId("depot"), top + (away.Normalized() * 5f));
        MatchStaging.AddFinished(match, SideId.Cyan, new DefinitionId("sawmill"), foot - (away.Normalized() * 5f));
        MatchStaging.AddGoods(match, above, StoreRole.Depot, [new GoodAmount(_wood, 60)]);
        Give(match, MatchOrder.StockShelf(SideId.Cyan, crane, _wood, true));
        match.RunTicks(1);
        MatchStaging.AddGoods(match, crane, StoreRole.Shelf, [new GoodAmount(_wood, 16)]);
        RunUntil(match, () => match.LastView!.Links.Any(link => link is { Load: not null, Share: > 0.6f and < 0.8f }), 90);
        Select(arena, crane);
        return (top + foot) * 0.5f;
    }

    /// <summary>The nearest edge of a Cliff that looks to the camera, whether or not the player has seen it.</summary>
    private static (System.Numerics.Vector3 Place, BuildRotation Rotation) NearestSite(MatchController match, Vector3 near)
    {
        MapTerrain terrain = match.Map!.Terrain;
        BuildingRecord foot = match.Definitions!.GetBuilding(new DefinitionId("hoist_foot"));
        System.Numerics.Vector2 size = new(2f, 2f);
        return Enumerable.Range(-60, 121)
            .SelectMany(x => Enumerable.Range(-60, 121).Select(z => near + new Vector3(x, 0f, z)))
            .Select(at => terrain.OnGround(at.ToNumerics()))
            .Where(at => terrain.IsAreaWalkable(at, 1f, 1f) && terrain.IsLevelArea(at, 1f, 1f))
            .OrderBy(at => at.ToGodot().DistanceSquaredTo(near))
            .SelectMany(at => new[] { BuildRotation.Deg0, BuildRotation.Deg90 }.Select(rotation => (Place: at, Rotation: rotation)))
            .First(site => HoistSites.FootOf(foot, site.Place, size, site.Rotation, terrain, match.Simulation!.BuildGrid) != null);
    }

    /// <summary>The place of a pipe's end at the wall of <paramref name="building"/> that looks into the Map.</summary>
    private static Vector3 BesideWall(MatchController match, EntityId building, ArenaBuildResult arena)
    {
        match.LastView!.TryGetBuilding(building, out Simulation.Views.BuildingView shown);
        float inward = LongCombinedStaging.InwardFromHq(arena).Z;
        return shown.Position.ToGodot() + new Vector3(0.5f, 0f, inward * ((shown.Footprint.Y * 0.5f) + 0.5f));
    }

    private static EntityId Finish(MatchController match, string type, Vector3 at)
    {
        EntityId added = MatchStaging.AddSite(match, SideId.Cyan, new DefinitionId(type), at);
        match.Simulation!.FinishConstruction(added);
        match.RedrawStaged();
        return added;
    }

    private static void RunUntil(MatchController match, Func<bool> isSo, int seconds)
    {
        for (int tick = 0; tick < seconds * TickRate.TicksPerSecond && !isSo(); tick++)
        {
            match.RunTicks(1);
        }
    }

    private static void Give(MatchController match, MatchOrder order) => match.Submit(order, outcome =>
    {
        if (!outcome.Succeeded)
        {
            GD.PushError($"{order.Kind} was refused: {outcome.Rejection}.");
        }
    });

    private static void Select(ArenaBuildResult arena, EntityId building) =>
        arena.PlayerInput.Selection.SelectSingleBuilding(arena.MatchController.GetBuildings(SideId.Cyan).First(each => each.Id == building));
}
