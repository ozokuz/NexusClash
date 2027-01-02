using System;
using System.Collections.Generic;
using NexusClash.Simulation.Buildings;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Goods;
using NexusClash.Simulation.Matches;
using NexusClash.Simulation.Units;

namespace NexusClash.Simulation.Bot;

/// <summary>
/// Retrains the Workers the Bot can spare into fighters, where its Faction has buildings for it: no
/// more at once than have a place and can be paid, and never the ones its economy needs. A Bot left
/// without anyone to build or to gather, and with no other way to get one, Retrains a fighter back.
/// </summary>
internal sealed partial class BotEconomyDirector
{
    public void TickRetraining(BotWorld w, bool hasFullReserve)
    {
        if (TryRetrainFighterBack(w, unit => unit.CanBuild) || TryRetrainFighterBack(w, unit => unit.Gathering != null))
        {
            return;
        }

        if (_isSavingForHero && hasFullReserve)
        {
            return;
        }

        foreach (BuildingState building in w.Buildings)
        {
            ValueList<RetrainRecord> changes = w.Match.Definitions.GetBuilding(building.Definition).Retrains;
            if (changes.Count == 0)
            {
                continue;
            }

            int free = FreePlacesAt(w, building);
            while (free > 0 && TryRetrainSpareWorker(w, building, changes, WorkersToKeep(w, hasFullReserve)))
            {
                free--;
            }
        }
    }

    /// <summary>
    /// True for a Unit on its way into a building to Retrain or to crew it, which does no other work. One
    /// that waits to Retrain at a building that takes nobody in is free to work while that building recovers.
    /// </summary>
    internal static bool IsGoingInside(BotWorld w, UnitState unit) =>
        !unit.Crewing.IsNone || (unit.Retraining is RetrainState order && w.Building(order.Building) is { IsClosedToUnits: false });

    /// <summary>
    /// Sends the nearest fighter or thief to become a Worker that <paramref name="fits"/> when the Side has none,
    /// nor one on the way, and nothing else can bring it one. True when a fighter goes.
    /// </summary>
    private static bool TryRetrainFighterBack(BotWorld w, Func<UnitRecord, bool> fits)
    {
        if (w.CountUnitsAndQueued(fits) > 0 || CanGetOtherwise(w, fits))
        {
            return false;
        }

        UnitState? fighter = null;
        BuildingState? at = null;
        DefinitionId job = default;
        float nearest = float.MaxValue;
        foreach (BuildingState building in w.Buildings)
        {
            ValueList<RetrainRecord> changes = w.Match.Definitions.GetBuilding(building.Definition).Retrains;
            if (changes.Count == 0 || FreePlacesAt(w, building) <= 0)
            {
                continue;
            }

            foreach (UnitState unit in w.Units)
            {
                float sqr = BotWorld.HorizontalSqrDistance(unit.Position, building.Position);
                if (!unit.IsAlive || (!w.IsFighter(unit) && (!w.IsThief(unit) || IsGoingInside(w, unit))) || sqr >= nearest)
                {
                    continue;
                }

                foreach (RetrainRecord change in changes)
                {
                    if (change.From == unit.Definition && fits(w.Match.Definitions.GetUnit(change.To)) && CanPayAfterPending(w, w.Match.RetrainCostAt(building, change)))
                    {
                        (fighter, at, job, nearest) = (unit, building, change.To, sqr);
                        break;
                    }
                }
            }
        }

        return fighter != null && at != null && w.Retrain(fighter.Id, at, job).Applied;
    }

    /// <summary>True when the Side has room for one more Unit and a finished building that brings one that <paramref name="fits"/>, or makes one it can pay for.</summary>
    private static bool CanGetOtherwise(BotWorld w, Func<UnitRecord, bool> fits)
    {
        if (!w.Match.HasRoomFor(w.Side, halfPlaces: 1))
        {
            return false;
        }

        foreach (BuildingState building in w.Buildings)
        {
            if (!building.IsOperational)
            {
                continue;
            }

            BuildingRecord record = w.Match.Definitions.GetBuilding(building.Definition);
            if ((record.Arrivals is ArrivalRecord arrivals && fits(w.Match.Definitions.GetUnit(arrivals.Unit)))
                || (FirstProduced(w, record, fits) is UnitRecord made && w.CanAfford(made.BuildCost)))
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>How many more Units <paramref name="building"/> can train than are inside or on their way; 0 while it takes nobody in.</summary>
    private static int FreePlacesAt(BotWorld w, BuildingState building) =>
        building.IsOperational && !building.IsClosedToUnits
            ? w.Match.Definitions.GetBuilding(building.Definition).Places - CountRetrainingAt(w, building.Id)
            : 0;

    /// <summary>Sends one spare Worker to become the affordable fighter the Side has fewest of; false when there is no such Worker or fighter.</summary>
    private bool TryRetrainSpareWorker(BotWorld w, BuildingState building, ValueList<RetrainRecord> changes, int desiredWorkers)
    {
        RetrainRecord? best = null;
        UnitState? worker = null;
        int fewest = int.MaxValue;
        foreach (RetrainRecord change in changes)
        {
            if (!IsWorker(w.Match.Definitions.GetUnit(change.From)) || !(BotRoster.IsFighter(w.Match.Definitions.GetUnit(change.To)) || BotRoster.IsThief(w.Match.Definitions.GetUnit(change.To)))
                || !CanPayAfterPending(w, w.Match.RetrainCostAt(building, change)) || !IsWanted(w, change.To))
            {
                continue;
            }

            int count = w.CountUnitsAndQueued(unit => unit.Id == change.To);
            if (count < fewest && PickSpareWorker(w, change.From, building, desiredWorkers) is UnitState spare)
            {
                best = change;
                worker = spare;
                fewest = count;
            }
        }

        return best != null && worker != null && w.Retrain(worker.Id, building, best.To).Applied;
    }

    /// <summary>
    /// The live <paramref name="job"/> that is missed least: one without work before one gathering,
    /// one gathering before one with cargo, and the nearest of those. Null when the Side needs all of
    /// them: a builder it has no second of, or a gatherer of no more than <paramref name="desiredWorkers"/>.
    /// </summary>
    private UnitState? PickSpareWorker(BotWorld w, DefinitionId job, BuildingState building, int desiredWorkers)
    {
        UnitRecord record = w.Match.Definitions.GetUnit(job);
        if ((record.CanBuild && w.CountLiveUnits(unit => unit.CanBuild) <= 1)
            || (record.Gathering != null && w.CountLiveUnits(unit => unit.Gathering != null) <= desiredWorkers))
        {
            return null;
        }

        UnitState? best = null;
        int bestPriority = int.MaxValue;
        float bestSqr = float.MaxValue;
        foreach (UnitState unit in w.Units)
        {
            if (!unit.IsAlive || unit.Hurt != null || unit.Definition != job || unit.Retraining != null || !unit.Crewing.IsNone
                || unit.Builder is { Phase: not BuilderPhase.Idle } || _placement.IsActiveStationScout(w, unit.Id) || w.IsAbroad(unit.Id))
            {
                continue;
            }

            int priority = unit.Gathering is not { Phase: not GatheringPhase.Idle } gathering ? 0 : gathering.HasCargo ? 2 : 1;
            float sqr = BotWorld.HorizontalSqrDistance(unit.Position, building.Position);
            if (priority < bestPriority || (priority == bestPriority && sqr < bestSqr))
            {
                best = unit;
                bestPriority = priority;
                bestSqr = sqr;
            }
        }

        return best;
    }

    /// <summary>True when the Stockpile covers <paramref name="cost"/> on top of the training its Units have still to pay for, and the Hoard the Side keeps is left.</summary>
    private static bool CanPayAfterPending(BotWorld w, GoodAmounts cost)
    {
        GoodAmounts stockpile = w.Stockpile;
        int weight = HoardRecord.WeightOf(cost, w.Match.Definitions.Goods);
        foreach (UnitState unit in w.Units)
        {
            weight += w.KeptHoard > 0 && PendingCost(w, unit) is GoodAmounts owed ? HoardRecord.WeightOf(owed, w.Match.Definitions.Goods) : 0;
        }

        if (!cost.IsEmpty && !w.SparesHoard(weight))
        {
            return false;
        }

        foreach (GoodAmount amount in cost)
        {
            int pending = 0;
            foreach (UnitState unit in w.Units)
            {
                pending += PendingCost(w, unit)?[amount.Good] ?? 0;
            }

            if (stockpile[amount.Good] < amount.Amount + pending)
            {
                return false;
            }
        }

        return true;
    }

    /// <summary>What the training <paramref name="unit"/> is on its way to will cost; null for a Unit that isn't.</summary>
    private static GoodAmounts? PendingCost(BotWorld w, UnitState unit) =>
        unit is { IsAlive: true, Retraining: RetrainState order } && w.Building(order.Building) is BuildingState at
            && w.Match.Definitions.GetBuilding(at.Definition).RetrainOf(unit.Definition, order.To) is RetrainRecord change
            ? w.Match.RetrainCostAt(at, change)
            : null;

    private static int CountRetrainingAt(BotWorld w, EntityId building)
    {
        int count = w.Match.CountInside(building);
        foreach (UnitState unit in w.Units)
        {
            if (unit.IsAlive && unit.Retraining?.Building == building)
            {
                count++;
            }
        }

        return count;
    }
}
