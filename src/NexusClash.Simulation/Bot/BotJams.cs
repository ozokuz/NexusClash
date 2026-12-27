using System.Collections.Generic;
using System.Numerics;
using NexusClash.Simulation.Matches;
using NexusClash.Simulation.Units;

namespace NexusClash.Simulation.Bot;

/// <summary>
/// Notices Workers that want to walk and get nowhere, such as two with Goods face to face in a gap that lets one through, and sends one of them back towards the HQ. Only where Goods are carried: there a
/// jam keeps a whole base waiting.
/// </summary>
internal sealed class BotJams
{
    /// <summary>How far a Worker has to get to count as walking, in metres.</summary>
    private const float Step = 1f;

    private readonly Dictionary<EntityId, (Vector3 Place, long Since)> _walkers = [];
    private readonly List<EntityId> _gone = [];

    public void Tick(BotWorld w)
    {
        if (w.Match.Stores == null || w.Hq is not { } hq)
        {
            return;
        }

        long patience = (long)(w.Tuning.JamSeconds * TickRate.TicksPerSecond);
        bool hasSentOne = false;
        foreach (UnitState unit in w.Units)
        {
            if (!unit.IsAlive || unit.Gathering == null || !unit.Mover.IsMoving || w.IsAbroad(unit.Id))
            {
                _walkers.Remove(unit.Id);
            }
            else if (!_walkers.TryGetValue(unit.Id, out (Vector3 Place, long Since) last) || BotWorld.HorizontalDistance(last.Place, unit.Position) > Step)
            {
                _walkers[unit.Id] = (unit.Position, w.Match.Tick);
            }
            else if (!hasSentOne && w.Match.Tick - last.Since >= patience)
            {
                // One at a time: with one of them gone the others get through.
                hasSentOne = w.Move(unit.Id, w.GetHqRallyPoint(hq), 1f).Applied;
                _walkers.Remove(unit.Id);
            }
        }

        foreach (EntityId walker in _walkers.Keys)
        {
            if (!w.IsLive(walker))
            {
                _gone.Add(walker);
            }
        }

        _gone.ForEach(walker => _walkers.Remove(walker));
        _gone.Clear();
    }
}
