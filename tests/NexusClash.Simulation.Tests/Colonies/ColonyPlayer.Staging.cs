using System.Collections.Generic;
using System.Linq;
using NexusClash.Simulation.Buildings;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Goods;
using NexusClash.Simulation.Matches;
using NexusClash.Simulation.Orders;
using NexusClash.Simulation.Roads;
using NexusClash.Simulation.Tests.Shared.Scenarios;
using NexusClash.Simulation.Weather;

namespace NexusClash.Simulation.Tests.Colonies;

/// <summary>A colony as this player would have it when a Tier begins, so that each step to the next Tier can be played by itself.</summary>
internal sealed partial class ColonyPlayer
{
    private const int InStore = 25;
    private bool _isStaging;

    /// <summary>
    /// Stands everything the plan says for the Tiers below <paramref name="tier"/> where this player would build it, with its roads, nine in ten of the people the Tier before allowed,
    /// some of every Good it makes, and the Weather of about that time. Nothing of it was dug up yet, so the Deposits are fuller than after a real hour.
    /// </summary>
    public void Stage(Match match, int tier)
    {
        _match = match;
        _isStaging = true;
        match.StageTier(side, tier);
        for (int tries = 0; tries < 150 && Missing(tiers: tier).FirstOrDefault(build => TryBuild(build)).Building != null; tries++)
        {
        }

        foreach (BuildingState building in Own().Where(building => building.Id != Hq.Id && (OnRoadsOnly || building.Definition.Value is "depot" or "cart_yard")).ToArray())
        {
            Join(building);
        }

        foreach (BuildingState home in Own().Where(building => tier > 1 && building.Id != Hq.Id && _match.HousingOf(building) > 0).ToArray())
        {
            home.Works.Begin(UpgradeKind.Stove, 0);
        }

        // By then it has its wires too, one Pylon after the other.
        StagePylons();
        UnitsAndGoods(tier);
        match.StageWeather(WeatherPhase.Calm, 240f, number: tier == 1 ? 3 : 6);
        _isStaging = false;
    }

    private void StagePylons()
    {
        for (int poles = 0; poles < 30 && LacksPylon() is var (near, suits) && Place(_match.Definitions.GetBuilding(new DefinitionId("pylon")), near, suits); poles++)
        {
        }
    }

    private void UnitsAndGoods(int tier)
    {
        int people = _match.UnitCapOf(side) * tier / (tier + 1) * 9 / 10;
        ScenarioStaging.SpawnNearHq(_match, side, _match.FactionOf(side).OpeningUnits[0].Unit, people - People().Count(), loaded: false, side);
        IEnumerable<DefinitionId> made = Own().Select(_match.ActiveRecipeOf).OfType<FactoryRecipeRecord>().SelectMany(recipe => recipe.Outputs).Select(output => output.Good);
        foreach (DefinitionId good in Own().Select(GatheredAt).OfType<DefinitionId>().Concat(made).Distinct().Where(good => !_match.Definitions.GetGood(good).IsWaste && Stock(good) < InStore).ToArray())
        {
            _match.StageGoods(Hq.Id, StoreRole.Depot, [new GoodAmount(good, InStore - Stock(good))]);
        }
    }

    /// <summary>Orders a building, or has it finished at once while a colony is staged.</summary>
    private void Raise(BuildingRecord record, PlacementCheck check)
    {
        if (_isStaging)
        {
            _match.AddBuilding(side, record.Id, check.Position);
        }
        else
        {
            Submit(MatchOrder.PlaceBuilding(side, record.Id, check.Placement));
        }
    }

    private void Lay((int X, int Z) from, (int X, int Z) to)
    {
        if (_isStaging)
        {
            _match.StageRoad(RoadKind.Dirt, from, to);
        }
        else
        {
            Submit(MatchOrder.PlaceRoad(side, RoadKind.Dirt, from, to));
        }
    }
}
