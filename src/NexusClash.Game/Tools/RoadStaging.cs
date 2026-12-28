using System;
using System.Linq;
using Godot;
using NexusClash.App;
using NexusClash.Match;
using NexusClash.Simulation;
using NexusClash.Simulation.Buildings;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Goods;
using NexusClash.Simulation.MapGeneration;
using NexusClash.Simulation.Matches;
using NexusClash.Simulation.Navigation;
using NexusClash.Simulation.Orders;
using NexusClash.Simulation.Roads;
using NexusClash.Systems.Construction;
using NexusClash.World;

namespace NexusClash.Tools;

/// <summary>
/// Stages the roads of Long Combined for the parity screenshot set: every kind laid beside a base on the Forest World, Elaran Workers laying
/// some on the Mineral Planet, roads up a Ramp, and one being drawn.
/// </summary>
internal static class RoadStaging
{
    public const string ShotPrefix = "hud_long_roads";
    public const string ForestShot = ShotPrefix;
    public const string MineralShot = "hud_long_roads_mineral_planet";
    public const string RampShot = "hud_long_roads_ramp";
    public const string DrawingShot = "hud_long_roads_drawing";

    private const int LogisticsPage = 6;

    /// <summary>Has the next match scene play Long Combined where <paramref name="shotId"/> is.</summary>
    public static void ChooseMatch(string shotId)
    {
        MatchSettings settings = LongCombinedStaging.SettingsFor(onMineralPlanet: shotId == MineralShot);
        if (shotId == MineralShot)
        {
            settings = settings with { Factions = [new DefinitionId("elarans"), new DefinitionId("clankers")] };
        }

        LongCombinedStaging.Play(settings, map => shotId == RampShot ? map with { ElevationLevels = 1, ElevationCoverage = 30 } : map);
    }

    /// <summary>Lays the roads of <paramref name="shotId"/> in <paramref name="arena"/> and returns the point to look at.</summary>
    public static Vector3 Stage(ArenaBuildResult arena, string shotId)
    {
        MatchController match = arena.MatchController;
        Vector3 hq = arena.PlayerHq.GlobalPosition;
        Vector3 inward = LongCombinedStaging.ClearInwardFromHq(arena);
        MatchStaging.SetGoods(match, SideId.Cyan, Goods(("ore", 60), ("stone", 90), ("bricks", 40), ("steel", 40), ("planks", 80)));
        if (shotId == RampShot)
        {
            return StageRamp(match, hq);
        }

        Vector3 At(float x, float z) => hq + (inward * new Vector3(x, 0f, z));
        MatchStaging.AddFinished(match, SideId.Cyan, new DefinitionId("depot"), At(5f, 2f));
        MatchStaging.AddFinished(match, SideId.Cyan, new DefinitionId("sawmill"), At(15f, 2f));
        match.RunTicks(2);
        Lay(match, RoadKind.Paved, At(1f, 5f), At(17f, 5f));
        Lay(match, RoadKind.Dirt, At(12.5f, 0f), At(12.5f, 11f));
        Lay(match, RoadKind.RailBed, At(1f, 8f), At(17f, 8f));
        if (shotId == MineralShot)
        {
            // Long enough for half of it, so that what is planned shows beside what is there.
            match.RunTicks(22 * TickRate.TicksPerSecond);
            Lay(match, RoadKind.None, At(1f, 5f), At(4f, 5f));
            match.RunTicks(1);
        }
        else
        {
            MatchStaging.SpawnUnit(match, SideId.Cyan, UnitIds.Worker, At(4f, 5f));
            EntityId walker = MatchStaging.SpawnUnit(match, SideId.Cyan, UnitIds.Worker, At(12.5f, 9.5f));
            match.RunTicks(2);
            arena.PlayerInput.Selection.SelectSingleUnit(match.GetUnits(SideId.Cyan).First(unit => unit.Id == walker));
        }

        return At(9f, 5f);
    }

    /// <summary>For <see cref="DrawingShot"/>, holds a paved road with a turn over the roads that are there.</summary>
    public static void Settle(NavSceneRoot nav, string shotId)
    {
        if (shotId != DrawingShot)
        {
            return;
        }

        ArenaBuildResult arena = nav.Arena!;
        Vector3 hq = arena.PlayerHq.GlobalPosition;
        Vector3 inward = LongCombinedStaging.InwardFromHq(arena);
        BuildingPlacementController placement = arena.PlacementController;
        placement.BeginPlacement(RoadTools.Paved);
        placement.DrawRoad(hq + (inward * new Vector3(12f, 0f, 11f)), hq + (inward * new Vector3(5f, 0f, 6f)), letGo: false);
        placement.SetProcess(false);
        nav.Hud!.BuildBar.ShowPage(LogisticsPage);
    }

    /// <summary>Every kind of road side by side up the Ramp nearest <paramref name="hq"/>.</summary>
    private static Vector3 StageRamp(MatchController match, Vector3 hq)
    {
        MapTerrain terrain = match.Map!.Terrain;
        MapRamp ramp = terrain.Ramps.MinBy(each => each.BottomLanding(terrain).ToGodot().DistanceTo(hq))!;
        Vector3 bottom = ramp.BottomLanding(terrain).ToGodot();
        Vector3 top = ramp.TopLanding(terrain).ToGodot();
        MatchStaging.SpawnUnit(match, SideId.Cyan, UnitIds.Worker, bottom);
        MatchStaging.SpawnUnit(match, SideId.Cyan, UnitIds.Worker, top);
        match.RunTicks(2);
        Vector3 up = (top - bottom) with { Y = 0f };
        Vector3 aside = up.Normalized().Cross(Vector3.Up);
        RoadKind[] kinds = [RoadKind.Dirt, RoadKind.Paved, RoadKind.RailBed];
        for (int i = 0; i < kinds.Length; i++)
        {
            Vector3 lane = aside * ((i - 1) * 1f);
            Lay(match, kinds[i], bottom - (up.Normalized() * 2f) + lane, top + (up.Normalized() * 2f) + lane);
        }

        match.RunTicks(2);
        return bottom.Lerp(top, 0.5f);
    }

    /// <summary>Has Cyan draw a road from <paramref name="from"/> to <paramref name="to"/>, or tear one up for <see cref="RoadKind.None"/>, with whoever is Idle.</summary>
    public static void Lay(MatchController match, RoadKind kind, Vector3 from, Vector3 to)
    {
        MatchStaging.SetTier(match, SideId.Cyan, TierStaging.Last);
        var grid = BuildGrid.For(match.StartSettings());
        grid.TryCellAt(from.ToNumerics(), out int fromX, out int fromZ);
        grid.TryCellAt(to.ToNumerics(), out int toX, out int toZ);
        EntityId[] workers = [.. match.GetUnits(SideId.Cyan).Where(unit => match.Definitions!.GetUnit(unit.Type).CanBuild).Select(unit => unit.Id)];
        MatchOrder order = kind == RoadKind.None
            ? MatchOrder.TearUpRoad(SideId.Cyan, (fromX, fromZ), (toX, toZ), units: workers)
            : MatchOrder.PlaceRoad(SideId.Cyan, kind, (fromX, fromZ), (toX, toZ), units: workers);
        match.Submit(order, outcome =>
        {
            if (!outcome.Succeeded)
            {
                throw new InvalidOperationException($"No {kind} road for the screenshot: {outcome.Rejection}.");
            }
        });
        match.RunTicks(1);
    }

    /// <summary>Lays a finished road along X or Z at once, whatever Deposit stands in its way, but none under a building: for a shot or a test on a Map that may change.</summary>
    public static void LayFinished(MatchController match, RoadKind kind, Vector3 from, Vector3 to)
    {
        var grid = BuildGrid.For(match.StartSettings());
        grid.TryCellAt(from.ToNumerics(), out int fromX, out int fromZ);
        grid.TryCellAt(to.ToNumerics(), out int toX, out int toZ);
        NavFootprint[] buildings = [.. match.Simulation!.Buildings.Select(building => building.NavFootprint)];
        for (int x = Math.Min(fromX, toX); x <= Math.Max(fromX, toX); x++)
        {
            for (int z = Math.Min(fromZ, toZ); z <= Math.Max(fromZ, toZ); z++)
            {
                System.Numerics.Vector3 cell = grid.CellCenter(x, z);
                if (!buildings.Any(ground => Math.Abs(cell.X - ground.Center.X) < ground.Size.X * 0.5f && Math.Abs(cell.Z - ground.Center.Z) < ground.Size.Y * 0.5f))
                {
                    MatchStaging.AddRoad(match, kind, (x, z), (x, z));
                }
            }
        }
    }

    private static GoodAmounts Goods(params (string Good, int Amount)[] goods) => [.. goods.Select(each => new GoodAmount(new DefinitionId(each.Good), each.Amount))];
}
