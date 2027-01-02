using System.Collections.Generic;
using System.Linq;
using NexusClash.Simulation.Buildings;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Matches;
using NexusClash.Simulation.Orders;
using NexusClash.Simulation.Units;

namespace NexusClash.Simulation.Bot;

/// <summary>
/// Sends Workers to carry off the Piles their Faction can use, where wrecks leave them: near the base, and where a
/// fight is over. The nearest Pile comes first, each Station keeps one gatherer, and nobody goes near enemies that fight.
/// </summary>
internal sealed partial class BotEconomyDirector
{
    private readonly List<UnitState> _enemiesNearPiles = new();

    /// <summary>True while <paramref name="unit"/> carries off a Pile: on its way there, filling up or bringing its cargo home.</summary>
    private static bool IsGatheringPile(UnitState unit) => unit.Gathering is { Phase: not GatheringPhase.Idle, Pile.IsNone: false };

    /// <summary>True when what <paramref name="unit"/> gathers lies where enemies fight: it leaves.</summary>
    private bool IsPileInDanger(BotWorld w, UnitState unit) =>
        w.Match.TryGetPile(unit.Gathering!.Pile, out GroundPile? pile) && IsInDanger(w, pile);

    private bool IsInDanger(BotWorld w, GroundPile pile)
    {
        float radius = w.Tuning.LocalThreatRadius;
        return _enemiesNearPiles.Exists(enemy => enemy.PicksTargets && BotWorld.HorizontalSqrDistance(enemy.Position, pile.Position) <= radius * radius);
    }

    /// <summary>Sends idle Workers, then those a Station can spare, while Piles hold more than the Workers on them carry. Runs once the gatherers are counted.</summary>
    private void SendWorkersToPiles(BotWorld w)
    {
        int free = w.Tuning.PileWorkers - w.Units.Count(unit => unit.IsAlive && IsGatheringPile(unit));
        if (free <= 0 || w.Match.Piles.Count == 0 || w.Hq is not BuildingState hq)
        {
            return;
        }

        foreach (GroundPile pile in PilesWorthATrip(w, hq))
        {
            int left = pile.Amount - w.Units.Where(unit => unit.IsAlive && unit.Gathering?.Pile == pile.Id).Sum(unit => RoomFor(w, unit, pile));
            while (free > 0 && left > 0 && PickWorkerForPile(w, pile) is UnitState worker)
            {
                int station = StationIndexOf(w, worker);
                if (!w.ForUnit(MatchOrderKind.GatherPile, worker.Id, pile.Id).Applied)
                {
                    break;
                }

                if (!_idleWorkersBuffer.Remove(worker) && station >= 0)
                {
                    _staff[station]--;
                }

                _gatheringWorkersBuffer.Remove(worker);
                left -= RoomFor(w, worker, pile);
                free--;
            }
        }
    }

    /// <summary>The Piles in sight that are safe, near enough and can be delivered, whose Good the Side doesn't have plenty of: the nearest to its HQ first.</summary>
    private List<GroundPile> PilesWorthATrip(BotWorld w, BuildingState hq)
    {
        List<(float Meters, GroundPile Pile)> found = [];
        foreach (GroundPile pile in w.Match.Piles)
        {
            if (!w.CanDeliver(pile.Good) || HasPlenty(w.Roster, pile.Good, w.Stockpile) || !w.Match.Fog.IsVisible(w.Side, pile.Position)
                || BotWorld.HorizontalDistance(hq.Position, pile.Position) > w.Tuning.PileMaxDistance || IsInDanger(w, pile))
            {
                continue;
            }

            float meters = w.FromHq(hq, pile.Position);
            if (meters <= w.Tuning.PileMaxDistance)
            {
                found.Add((meters, pile));
            }
        }

        return [.. found.OrderBy(entry => entry.Meters).Select(entry => entry.Pile)];
    }

    /// <summary>The nearest Worker that gathers what <paramref name="pile"/> holds and has nothing else to deliver: an idle one no empty Station needs, else one its Station can spare.</summary>
    private UnitState? PickWorkerForPile(BotWorld w, GroundPile pile)
    {
        int emptyStations = CountEmptyStations(w);
        UnitState? idle = _idleWorkersBuffer.Count > emptyStations ? NearestTo(w, pile, _idleWorkersBuffer) : null;
        return idle != null || emptyStations > 0
            ? idle
            : NearestTo(w, pile, _gatheringWorkersBuffer.Where(unit => StationIndexOf(w, unit) is int station && station >= 0 && _staff[station] > 1));
    }

    private static UnitState? NearestTo(BotWorld w, GroundPile pile, IEnumerable<UnitState> workers) => workers
        .Where(unit => RoomFor(w, unit, pile) > 0 && (!unit.Gathering!.HasCargo || unit.Gathering.CargoType == pile.Good))
        .MinBy(unit => BotWorld.HorizontalSqrDistance(unit.Position, pile.Position));

    private static int RoomFor(BotWorld w, UnitState unit, GroundPile pile) =>
        w.Match.Definitions.GetUnit(unit.Definition).Gathering is GatheringRecord gathering && (gathering.Gathers(pile.Good) || w.Match.ComesHere(pile.Good))
            ? gathering.CarryCapacity - unit.Gathering!.CargoAmount
            : 0;
}
