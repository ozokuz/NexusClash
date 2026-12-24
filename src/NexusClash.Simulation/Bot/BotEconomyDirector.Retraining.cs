using System.Collections.Generic;
using NexusClash.Simulation.Buildings;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Goods;
using NexusClash.Simulation.Matches;
using NexusClash.Simulation.Units;

namespace NexusClash.Simulation.Bot;

/// <summary>
/// Retrains the Workers the Bot can spare into fighters, where its Faction has buildings for it: no
/// more at once than have a place and can be paid, and never the ones its economy needs.
/// </summary>
internal sealed partial class BotEconomyDirector
{
    public void TickRetraining(BotWorld w, bool hasFullReserve)
    {
        foreach (BuildingState building in w.Buildings)
        {
            ValueList<RetrainRecord> changes = w.Match.Definitions.GetBuilding(building.Definition).Retrains;
            if (changes.Count == 0 || !building.IsOperational || building.IsClosedToUnits)
            {
                continue;
            }

            int free = w.Match.Definitions.GetBuilding(building.Definition).Places - CountRetrainingAt(w, building.Id);
            while (free > 0 && TryRetrainSpareWorker(w, building, changes, DesiredWorkers(w, hasFullReserve)))
            {
                free--;
            }
        }
    }

    /// <summary>
    /// True for a Unit on its way to Retrain, which does no other work. One whose building takes
    /// nobody in for now is free to work: the Bot would otherwise wait for a building it doesn't mend.
    /// </summary>
    internal static bool IsCommittedToRetrain(BotWorld w, UnitState unit) =>
        unit.Retraining is RetrainState order && w.Building(order.Building) is { IsClosedToUnits: false };

    /// <summary>Sends one spare Worker to become the affordable fighter the Side has fewest of; false when there is no such Worker or fighter.</summary>
    private bool TryRetrainSpareWorker(BotWorld w, BuildingState building, ValueList<RetrainRecord> changes, int desiredWorkers)
    {
        RetrainRecord? best = null;
        UnitState? worker = null;
        int fewest = int.MaxValue;
        foreach (RetrainRecord change in changes)
        {
            if (!IsWorker(w.Match.Definitions.GetUnit(change.From)) || !BotRoster.IsFighter(w.Match.Definitions.GetUnit(change.To))
                || !CanPayAfterPending(w, change.Cost))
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

        return best != null && w.Retrain(worker!.Id, building, best.To).Applied;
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
            if (!unit.IsAlive || unit.Definition != job || unit.Retraining != null
                || unit.Builder is { Phase: not BuilderPhase.Idle } || _placement.IsActiveStationScout(w, unit.Id))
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

    /// <summary>True when the Stockpile covers <paramref name="cost"/> on top of the training its Units have still to pay for.</summary>
    private static bool CanPayAfterPending(BotWorld w, GoodAmounts cost)
    {
        GoodAmounts stockpile = w.Stockpile;
        foreach (GoodAmount amount in cost)
        {
            int pending = 0;
            foreach (UnitState unit in w.Units)
            {
                if (unit is { IsAlive: true, Retraining: RetrainState order } && w.Building(order.Building) is BuildingState at)
                {
                    pending += w.Match.Definitions.GetBuilding(at.Definition).RetrainOf(unit.Definition, order.To)?.Cost[amount.Good] ?? 0;
                }
            }

            if (stockpile[amount.Good] < amount.Amount + pending)
            {
                return false;
            }
        }

        return true;
    }

    private static int CountRetrainingAt(BotWorld w, EntityId building)
    {
        int count = 0;
        foreach (UnitState unit in w.Units)
        {
            if (unit.IsAlive && unit.Retraining?.Building == building)
            {
                count++;
            }
        }

        foreach (UnitState unit in w.Match.UnitsInside)
        {
            if (unit.Inside == building)
            {
                count++;
            }
        }

        return count;
    }
}
