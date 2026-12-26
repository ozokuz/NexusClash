using System;
using System.Linq;
using System.Numerics;
using NexusClash.Simulation.Buildings;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Goods;
using NexusClash.Simulation.Matches;
using NexusClash.Simulation.Orders;

namespace NexusClash.Simulation.Tests.Shared.Scenarios;

/// <summary>What the same Capitals have of the rest of Industry and Logistics (#192): a burning furnace, two hoists, and then patterns and balloons, or a Master's workshop and a pipe. A charge is gone as soon as it is set, so none is here.</summary>
internal static partial class LargeLongMatch
{
    private const int Hoists = 2;
    private const int HoistReach = 80;
    private const int Balloons = 3;
    private static readonly string[] _works = ["blasting_powder", "cliff_hoists", "everburning_furnace"];
    private static readonly DefinitionId _furnace = new("everburning_furnace");
    private static readonly DefinitionId _mast = new("balloon_mast");
    private static readonly DefinitionId _hoist = new("cliff_hoist");

    private static void AddWorks(Match match, SideId side, bool isEven)
    {
        match.StageTechnologies(side, [.. _works.Append(isEven ? "standard_patterns" : "master_works").Append(isEven ? "cargo_balloons" : "buried_pipes").Select(id => new DefinitionId(id))]);
        EntityId furnace = ScenarioStaging.AddNearHq(match, side, _furnace, finished: true, Reach);
        match.StageGoods(furnace, StoreRole.InTray, match.ActiveRecipeOf(match.GetBuilding(furnace))!.Inputs.Times(20));
        for (int i = 0; i < Hoists; i++)
        {
            AddHoist(match, side);
        }

        EntityId mill = ScenarioStaging.AddNearHq(match, side, _mill, finished: true, Reach);
        match.StageGoods(mill, StoreRole.InTray, [new GoodAmount(ShippedGoods.Wood, 200)]);
        if (isEven)
        {
            match.GetBuilding(mill).KnowHow.IsCopy = true;
            for (int i = 0; i < Balloons; i++)
            {
                EntityId near = Finish(match, ScenarioStaging.AddNearHq(match, side, _mast, finished: false, Reach));
                Finish(match, ScenarioStaging.AddNearHq(match, side, _mast, finished: false, Reach, from: 40f));
                match.Submit(side, MatchOrder.StockShelf(side, near, ShippedGoods.Wood, true));
            }
        }
        else
        {
            match.Submit(side, MatchOrder.NameMaster(side, mill, true));
            AddPipe(match, side);
        }
    }

    /// <summary>The nearest free edge of a Cliff to the HQ, however high it lies.</summary>
    private static void AddHoist(Match match, SideId side)
    {
        BuildingRecord hoist = match.Definitions.GetBuilding(_hoist);
        BuildingRecord foot = match.Definitions.GetBuilding(hoist.KnowHow!.Link!.Foot!.Value);
        Vector3 hq = match.GetBuilding(match.StartingHqOf(side)).Position;
        BuildRotation[] rotations = Enum.GetValues<BuildRotation>();
        (Vector3 at, BuildRotation rotation) = Enumerable.Range(-HoistReach, (2 * HoistReach) + 1)
            .SelectMany(x => Enumerable.Range(-HoistReach, (2 * HoistReach) + 1).Select(z => hq + new Vector3(x, 0f, z)))
            .OrderBy(at => Vector3.DistanceSquared(at, hq))
            .Select(at => at with { Y = match.GroundHeightAt(at) })
            .SelectMany(at => rotations.Select(rotation => (at, rotation)))
            .First(site => HoistSites.FootOf(foot, site.at, new(hoist.WidthCells, hoist.DepthCells), site.rotation, match.Map!.Terrain, match.BuildGrid) is BuildPlacement below
                && IsFree(hoist, site.at) && IsFree(foot, match.BuildGrid.CenterOf(foot, below)));
        match.Submit(side, MatchOrder.StockShelf(side, match.AddBuilding(side, _hoist, at, rotation), ShippedGoods.Wood, true));

        bool IsFree(BuildingRecord record, Vector3 at) => ScenarioStaging.KeepsClear(match, record, at) && ScenarioStaging.HasRoom(match, record, at);
    }

    /// <summary>A pipe for water between the HQ and the Depot nearest to it.</summary>
    private static void AddPipe(Match match, SideId side)
    {
        BuildingState hq = match.GetBuilding(match.StartingHqOf(side));
        BuildingState depot = match.Buildings.Where(building => building.Side == side && building != hq && match.Stores!.At(building.Id)?.Depot != null).MinBy(building => Vector3.Distance(building.Position, hq.Position))!;
        EntityId end = EndBeside(match, side, hq);
        EndBeside(match, side, depot);
        match.Submit(side, MatchOrder.StockShelf(side, end, new("water"), true));
    }

    private static EntityId EndBeside(Match match, SideId side, BuildingState host) =>
        Finish(match, match.AddBuilding(side, new("pipe_end"), host.Position + new Vector3(0.5f, 0f, (host.Footprint.Y * 0.5f) + 0.5f), underConstruction: true));

    private static EntityId Finish(Match match, EntityId building)
    {
        match.FinishConstruction(building);
        return building;
    }
}
