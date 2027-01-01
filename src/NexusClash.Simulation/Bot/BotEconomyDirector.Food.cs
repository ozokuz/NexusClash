using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using NexusClash.Simulation.Buildings;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Goods;
using NexusClash.Simulation.Matches;
using NexusClash.Simulation.Orders;
using NexusClash.Simulation.Units;

namespace NexusClash.Simulation.Bot;

/// <summary>
/// Two simple rules that keep a Bot going where Goods lie in stores and people eat: some Workers stay free to haul, and short of food it gathers what
/// grows wild. What is made of it or in its place, <see cref="PlanSupply"/> sees to.
/// </summary>
internal sealed partial class BotEconomyDirector
{
    /// <summary>How many Workers the HQ wants to haul; 0 where nobody does.</summary>
    private static int HaulersWanted(BotWorld w) => w.Hq is BuildingState hq ? w.Match.Stores?.At(hq.Id)?.Haulers ?? 0 : 0;

    /// <summary>
    /// Takes as many of the idle Workers as the HQ wants haulers off the list of those that get another job: nothing is built or made without them. Never more than half
    /// of its Workers, as a colony that lost many has nothing to haul either when nobody gathers or cooks.
    /// </summary>
    private void LeaveHaulersFree(BotWorld w)
    {
        _haulersBuffer.Clear();
        int free = SimMath.Min(HaulersWanted(w), (w.Units.Count(unit => unit is { IsAlive: true, Gathering: not null }) + 1) / 2);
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

        CallHaulersHome(w);
    }

    /// <summary>Has those left free to haul come into the circle of the HQ: one that stands idle beside a far Station is never taken for it.</summary>
    private void CallHaulersHome(BotWorld w)
    {
        foreach (UnitState hauler in _haulersBuffer)
        {
            if (!hauler.Mover.IsMoving || hauler.Gathering is { Phase: not GatheringPhase.Idle })
            {
                CallHome(w, hauler);
            }
        }
    }

    /// <summary>Stops <paramref name="worker"/>, which goes on gathering what there is enough of until it is told something else, and has it wait where haulers are taken from.</summary>
    private static void CallHome(BotWorld w, UnitState worker)
    {
        float reach = w.Match.Stores!.Rules.DepotReach;
        float meters = BotWorld.HorizontalDistance(worker.Position, w.Hq!.Position);
        if (w.Match.Stores.HaulOf(worker.Id) == null && (meters > reach || worker.Gathering is { Phase: not GatheringPhase.Idle }))
        {
            w.Move(worker.Id, meters > reach ? Vector3.Lerp(w.Hq.Position, worker.Position, 0.5f * reach / meters) : worker.Position, 0.25f * reach);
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
            if (unit is { IsAlive: true, Hurt: null, NeedTrip: null, Retraining: null, Crewing.IsNone: true, Gathering: { HasCargo: false } job, Builder: null or { Phase: BuilderPhase.Idle } }
                && job.Station != station.Id && w.Match.Stores?.AskOf(unit.Id) == null && w.Match.Definitions.GetUnit(unit.Definition).Gathering!.Gathers(good) && !_placement.IsActiveStationScout(w, unit.Id) && !w.IsAbroad(unit.Id)
                && (nearest == null || BotWorld.HorizontalSqrDistance(unit.Position, station.Position) < BotWorld.HorizontalSqrDistance(nearest.Position, station.Position)))
            {
                nearest = unit;
            }
        }

        return nearest;
    }

    /// <summary>True when what there is lasts for less than a few warnings (<see cref="BotTuningRecord.FoodWarnings"/>): it takes a while until more comes in.</summary>
    internal static bool IsShortOfFood(BotWorld w) => w.Match.FoodOf(w.Side) is FoodState food && food.Seconds < w.Match.Mode.People!.LowFoodSeconds * w.Tuning.FoodWarnings;

    /// <summary>True for the Station of what its people eat while they have little of it. It gives nobody to another Station, as <see cref="TickFood"/> would only send them back.</summary>
    private static bool FeedsTheHungry(BotWorld w, int station) => IsShortOfFood(w) && WildFood(w).Any(food => food.Good == w.Roster.StationGoods[station]);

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
