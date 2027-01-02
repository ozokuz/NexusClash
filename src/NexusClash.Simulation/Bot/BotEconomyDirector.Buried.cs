using System.Collections.Generic;
using System.Linq;
using NexusClash.Simulation.Buildings;
using NexusClash.Simulation.Matches;
using NexusClash.Simulation.Orders;
using NexusClash.Simulation.Units;

namespace NexusClash.Simulation.Bot;

/// <summary>Who digs out a building that a piece of a fill came to lie on.</summary>
internal sealed partial class BotEconomyDirector
{
    private const int DiggersEach = 2;

    /// <summary>Sends two Workers to the first of its buildings that is buried, unless somebody is on it already.</summary>
    public void TickBuried(BotWorld w)
    {
        if (w.Match.MovingPieces.Count == 0 || w.Hq is not { IsUnderConstruction: false } hq)
        {
            return;
        }

        foreach (BuildingState building in w.Match.Buildings)
        {
            if (building.Side != w.Side || !building.IsAlive || w.Match.PieceOver(building) is not DepositState piece)
            {
                continue;
            }

            List<UnitState> workers = [.. w.Units.Where(unit => unit is { IsAlive: true, Gathering: not null, Builder: not null, Hero: null })];
            if (workers.Exists(worker => w.Match.ClearErrandOf(worker.Id)?.Target == piece.Id))
            {
                return;
            }

            EntityId[] sent = [.. workers.Where(worker => worker is { CanWork: true, Hurt: null } && worker.Builder!.ConstructionSite.IsNone && !w.Match.HasClearErrand(worker.Id) && !w.IsAbroad(worker.Id) && !IsGoingInside(w, worker))
                .OrderBy(worker => BotWorld.HorizontalSqrDistance(worker.Position, building.Position)).ThenBy(worker => worker.Id.Value).Take(DiggersEach).Select(worker => worker.Id)];
            if (sent.Length > 0)
            {
                w.Submit(MatchOrder.ForUnits(MatchOrderKind.Clear, hq.Side, sent, piece.Id));
            }

            return;
        }
    }
}
