using System.Linq;
using Godot;
using NexusClash.App;
using NexusClash.Entities.Buildings;
using NexusClash.Match;
using NexusClash.Simulation;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Goods;
using NexusClash.Simulation.Matches;
using NexusClash.Simulation.Orders;
using NexusClash.Simulation.Roads;
using NexusClash.World;

namespace NexusClash.Tools;

/// <summary>
/// Stages a small colony of Long Combined for the parity screenshot set: a Depot, a Sawmill nobody collects from, a hungry Brickworks and a
/// half supplied Construction site, each with its Goods on pallets, and one of them selected.
/// </summary>
internal static class LongStoresStaging
{
    public const string TraysShot = "hud_long_trays";
    public const string DepotShot = "hud_long_depot";
    public const string SiteShot = "hud_long_site";

    /// <summary>The HQ selected, with its circle and its haulers at work, the Sawmill with First call and a Brickworks in no circle.</summary>
    public const string HaulersShot = "hud_long_haulers";

    /// <summary>A Depot held where it would serve part of the colony, and a Brickworks that stays in no circle.</summary>
    public const string PlacingShot = "hud_long_depot_placing";

    /// <summary>A colony at a standstill for several reasons, with the Toolmaker selected, whose chain leads past the Sawmill.</summary>
    public const string StoppedShot = "hud_long_stopped";

    private const int SecondsOfHauling = 9;

    public static readonly string[] Shots = [TraysShot, DepotShot, SiteShot, HaulersShot, PlacingShot, StoppedShot];

    /// <summary>Stands the colony beside the HQ of <paramref name="arena"/>, selects what <paramref name="shotId"/> is about and returns the point to look at.</summary>
    public static Vector3 Stage(ArenaBuildResult arena, string shotId)
    {
        MatchController match = arena.MatchController;
        Vector3 hq = arena.PlayerHq.GlobalPosition;
        Vector3 inward = new(hq.X < 0f ? 1f : -1f, 0f, hq.Z < 0f ? 1f : -1f);
        if (shotId is HaulersShot or PlacingShot)
        {
            return StageHaulers(arena, hq, inward, shotId == PlacingShot);
        }

        if (shotId == StoppedShot)
        {
            return StageStopped(arena, hq, inward);
        }

        EntityId depot = MatchStaging.AddFinished(match, SideId.Cyan, new DefinitionId("depot"), hq + (inward * new Vector3(9f, 0f, 1f)));
        EntityId mill = MatchStaging.AddFinished(match, SideId.Cyan, new DefinitionId("sawmill"), hq + (inward * new Vector3(16f, 0f, 5f)));
        EntityId brickworks = MatchStaging.AddFinished(match, SideId.Cyan, new DefinitionId("brickworks"), hq + (inward * new Vector3(1f, 0f, 10f)));
        MatchStaging.AddGoods(match, depot, StoreRole.Depot, Goods(("planks", 48), ("stone", 34), ("ore", 21), ("bricks", 9)));
        MatchStaging.AddGoods(match, mill, StoreRole.InTray, Goods(("wood", 12)));
        MatchStaging.AddGoods(match, mill, StoreRole.OutTray, Goods(("planks", 20), ("sawdust", 5)));
        MatchStaging.AddGoods(match, brickworks, StoreRole.OutTray, Goods(("bricks", 4)));
        EntityId site = MatchStaging.AddSite(match, SideId.Cyan, new DefinitionId("toolmaker"), hq + (inward * new Vector3(17f, 0f, -3f)));
        MatchStaging.AddGoods(match, site, StoreRole.Site, Goods(("planks", 16), ("stone", 3)));

        EntityId chosen = shotId == DepotShot ? depot : shotId == SiteShot ? site : mill;
        arena.PlayerInput.Selection.SelectSingleBuilding(match.GetBuildings(SideId.Cyan).First(building => building.Id == chosen));
        return hq + (inward * new Vector3(9f, 0f, 3f));
    }

    /// <summary>The alarm list looks only now and then, so the shot makes it look now.</summary>
    public static void Settle(NavSceneRoot nav, string shotId) => nav.Hud?.Alarms.Refresh();

    /// <summary>Where the Depot of <see cref="PlacingShot"/> is held.</summary>
    public static Vector3 PlacingSpot(ArenaBuildResult arena) => arena.CameraController.FocusPoint;

    private static Vector3 StageHaulers(ArenaBuildResult arena, Vector3 hq, Vector3 inward, bool isPlacing)
    {
        MatchController match = arena.MatchController;
        EntityId mill = MatchStaging.AddFinished(match, SideId.Cyan, new DefinitionId("sawmill"), hq + (inward * new Vector3(10f, 0f, 1f)));
        MatchStaging.AddSite(match, SideId.Cyan, new DefinitionId("toolmaker"), hq + (inward * new Vector3(3f, 0f, 9f)));
        MatchStaging.AddFinished(match, SideId.Cyan, new DefinitionId("brickworks"), hq + (inward * new Vector3(isPlacing ? 20f : 16f, 0f, 9f)));
        MatchStaging.AddGoods(match, mill, StoreRole.OutTray, Goods(("planks", 20), ("sawdust", 5)));
        match.Submit(MatchOrder.SetFirstCall(SideId.Cyan, mill, true));
        if (isPlacing)
        {
            MatchStaging.AddFinished(match, SideId.Cyan, new DefinitionId("glassworks"), hq + (inward * new Vector3(19f, 0f, -4f)));
            MatchStaging.AddFinished(match, SideId.Cyan, new DefinitionId("sawmill"), hq + (inward * new Vector3(33f, 0f, 2f)));
            match.RunTicks(1);
            return hq + (inward * new Vector3(18f, 0f, 3f));
        }

        // The Clankers carry only where a road leads.
        RoadStaging.Lay(match, RoadKind.Dirt, hq, hq + (inward * new Vector3(10f, 0f, 1f)));
        RoadStaging.Lay(match, RoadKind.Dirt, hq, hq + (inward * new Vector3(3f, 0f, 9f)));
        match.Submit(MatchOrder.SetHaulers(SideId.Cyan, match.PlayerHq!.Id, 3));
        match.RunTicks(SecondsOfHauling * TickRate.TicksPerSecond);
        arena.PlayerInput.Selection.SelectSingleBuilding(match.PlayerHq);
        return hq + (inward * new Vector3(6f, 0f, 4f));
    }

    private static Vector3 StageStopped(ArenaBuildResult arena, Vector3 hq, Vector3 inward)
    {
        MatchController match = arena.MatchController;
        EntityId mill = MatchStaging.AddFinished(match, SideId.Cyan, new DefinitionId("sawmill"), hq + (inward * new Vector3(10f, 0f, 1f)));
        EntityId toolmaker = MatchStaging.AddFinished(match, SideId.Cyan, new DefinitionId("toolmaker"), hq + (inward * new Vector3(3f, 0f, 9f)));
        EntityId brickworks = MatchStaging.AddFinished(match, SideId.Cyan, new DefinitionId("brickworks"), hq + (inward * new Vector3(14f, 0f, 9f)));
        MatchStaging.AddFinished(match, SideId.Cyan, new DefinitionId("glassworks"), hq + (inward * new Vector3(19f, 0f, -4f)));
        RoadStaging.Lay(match, RoadKind.Dirt, hq, hq + (inward * new Vector3(10f, 0f, 1f)));
        RoadStaging.Lay(match, RoadKind.Dirt, hq, hq + (inward * new Vector3(3f, 0f, 9f)));
        MatchStaging.SetGoods(match, SideId.Cyan, []);
        MatchStaging.AddGoods(match, mill, StoreRole.OutTray, Goods(("planks", 60)));
        MatchStaging.AddGoods(match, toolmaker, StoreRole.InTray, Goods(("metal", 4)));
        match.Submit(MatchOrder.SetHaulers(SideId.Cyan, match.PlayerHq!.Id, 0));
        EntityId[] workers = [.. match.GetUnits(SideId.Cyan).Select(unit => unit.Id)];
        match.Submit(MatchOrder.ForUnits(MatchOrderKind.Crew, SideId.Cyan, [workers[0]], toolmaker));
        match.Submit(MatchOrder.ForUnits(MatchOrderKind.Crew, SideId.Cyan, [workers[1]], mill));
        match.Submit(MatchOrder.ForUnits(MatchOrderKind.Crew, SideId.Cyan, [workers[2]], brickworks));
        match.RunTicks(SecondsOfHauling * TickRate.TicksPerSecond);
        arena.PlayerInput.Selection.SelectSingleBuilding(match.GetBuildings(SideId.Cyan).First(building => building.Id == toolmaker));
        return hq + (inward * new Vector3(9f, 0f, 4f));
    }

    private static GoodAmounts Goods(params (string Good, int Amount)[] goods) => [.. goods.Select(each => new GoodAmount(new DefinitionId(each.Good), each.Amount))];
}
