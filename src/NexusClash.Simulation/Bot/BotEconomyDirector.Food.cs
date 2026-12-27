using System.Collections.Generic;
using System.Linq;
using NexusClash.Simulation.Buildings;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Goods;
using NexusClash.Simulation.Matches;
using NexusClash.Simulation.Orders;
using NexusClash.Simulation.Units;

namespace NexusClash.Simulation.Bot;

/// <summary>
/// Two simple rules that keep a Bot going where Goods lie in stores and people eat: some Workers stay free to haul, and short of food it gathers what
/// grows wild. It cooks nothing yet.
/// </summary>
internal sealed partial class BotEconomyDirector
{
    /// <summary>Takes as many of the idle Workers as the HQ wants haulers off the list of those that get another job: nothing is built or made without them.</summary>
    private void LeaveHaulersFree(BotWorld w)
    {
        _haulersBuffer.Clear();
        int free = w.Hq is BuildingState hq ? w.Match.Stores?.At(hq.Id)?.Haulers ?? 0 : 0;
        // Those who haul already go on: a trip that ends half way brings nothing.
        for (int turn = 0; turn < 2; turn++)
        {
            for (int i = _idleWorkersBuffer.Count - 1; i >= 0 && free > 0; i--)
            {
                if (turn == 1 || w.Match.Stores!.DepotOfHauler(_idleWorkersBuffer[i].Id) == w.Hq!.Id)
                {
                    _haulersBuffer.Add(_idleWorkersBuffer[i]);
                    _idleWorkersBuffer.RemoveAt(i);
                    free--;
                }
            }
        }
    }

    /// <summary>Places the Station for wild food when there is little to eat and none stands; true when it placed one.</summary>
    private bool TryPlaceFoodStation(BotWorld w)
    {
        if (!IsShortOfFood(w))
        {
            return false;
        }

        foreach ((DefinitionId good, BuildingRecord station) in WildFood(w))
        {
            if (w.HasActiveOrBuildingStationServingDeposits(good))
            {
                return false;
            }

            if (w.MayPlace(station.Id) && _placement.TryPlaceResourceStation(w, station.Id, good))
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>Sends one more Worker with empty hands to the Station for wild food while there is little to eat and too few gather it.</summary>
    public void TickFood(BotWorld w)
    {
        if (!IsShortOfFood(w))
        {
            return;
        }

        foreach ((DefinitionId good, _) in WildFood(w))
        {
            if (w.FindBestOperationalStationWithDeposits(good) is BuildingState station)
            {
                int gatherers = _gatheringWorkersBuffer.FindAll(unit => unit.Gathering!.Station == station.Id).Count;
                if (gatherers * w.Tuning.EatersPerGatherer < w.Match.FoodOf(w.Side)!.Value.Eaters && NearestFreeGatherer(w, station, good) is UnitState worker)
                {
                    w.ForUnit(MatchOrderKind.AssignWorker, worker.Id, station.Id);
                }

                return;
            }
        }
    }

    private UnitState? NearestFreeGatherer(BotWorld w, BuildingState station, DefinitionId good)
    {
        UnitState? nearest = null;
        foreach (UnitState unit in w.Units)
        {
            if (unit is { IsAlive: true, NeedTrip: null, Retraining: null, Crewing.IsNone: true, Gathering: { HasCargo: false } job, Builder: null or { Phase: BuilderPhase.Idle } }
                && job.Station != station.Id && w.Match.Definitions.GetUnit(unit.Definition).Gathering!.Gathers(good) && !_placement.IsActiveStationScout(w, unit.Id) && !w.IsAbroad(unit.Id)
                && (nearest == null || BotWorld.HorizontalSqrDistance(unit.Position, station.Position) < BotWorld.HorizontalSqrDistance(nearest.Position, station.Position)))
            {
                nearest = unit;
            }
        }

        return nearest;
    }

    /// <summary>True when what there is lasts for less than a few warnings (<see cref="BotTuningRecord.FoodWarnings"/>): it takes a while until more comes in.</summary>
    internal static bool IsShortOfFood(BotWorld w) => w.Match.FoodOf(w.Side) is FoodState food && food.Seconds < w.Match.Mode.People!.LowFoodSeconds * w.Tuning.FoodWarnings;

    /// <summary>True for a Station that gathers what its people can eat.</summary>
    private static bool IsForFood(BotWorld w, BuildingState building) => w.StationGoodOf(building) is DefinitionId good && WildFood(w).Any(food => food.Good == good);

    /// <summary>What its people can eat as it is gathered, with the Station for it.</summary>
    private static IEnumerable<(DefinitionId Good, BuildingRecord Station)> WildFood(BotWorld w)
    {
        FactionRecord faction = w.Match.FactionOf(w.Side);
        foreach (GoodAmount choice in faction.NeedFor(NeedKind.Food)?.Choices ?? [])
        {
            foreach (DefinitionId id in faction.Buildings)
            {
                if (w.Match.Definitions.GetBuilding(id) is { } building && building.StationGood == choice.Good)
                {
                    yield return (choice.Good, building);
                }
            }
        }
    }
}
