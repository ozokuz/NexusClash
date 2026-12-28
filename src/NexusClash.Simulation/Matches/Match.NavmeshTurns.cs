using System.Collections.Generic;
using NexusClash.Simulation.Navigation;
using NexusClash.Simulation.Units;

namespace NexusClash.Simulation.Matches;

/// <summary>
/// What many Deposits that fall or come back at once, and many Units that want a new way after it, may cost in one tick. An emptied Deposit
/// stands in everybody's way, for paths, avoidance and sites alike, until it has its turn to leave the navmesh. One that is to come back
/// isn't there before its turn, so nothing ever stands on ground that paths still lead over. Buildings and other solids never wait.
/// </summary>
public sealed partial class Match
{
    /// <summary>The most Deposits that enter or leave the navmesh in one tick.</summary>
    internal const int MostDepositTurns = 8;

    /// <summary>For how many ticks a change of the navmesh sends Units looking for new ways, each in its turn.</summary>
    private const int TicksOfNewPaths = 8;

    /// <summary>The empty Deposits that are still in the navmesh, in the order they were emptied.</summary>
    private readonly List<EntityId> _leaving = [];

    /// <summary>How many Deposits have entered or left the navmesh in this tick. Not state: every tick starts at 0.</summary>
    private int _depositTurns;

    /// <summary>False when one more Deposit has to wait for the next tick before it may come.</summary>
    private bool HasDepositTurn => _depositTurns < MostDepositTurns;

    /// <summary>Puts <paramref name="deposit"/> in everybody's way. What a match is staged with takes nobody's turn.</summary>
    private void EnterNavmesh(DepositState deposit)
    {
        if (_leaving.Remove(deposit.Id))
        {
            // It came back before it had left.
            return;
        }

        Pathfinder.SetFootprint(deposit.Id, FootprintOf(deposit));
        if (_inStep)
        {
            _depositTurns++;
        }
    }

    /// <summary>Lets those leave the navmesh that have waited longest, as many as this tick has turns left. They go with the tick's other removals.</summary>
    private void LetDepositsLeave()
    {
        int count = SimMath.Clamp(MostDepositTurns - _depositTurns, 0, _leaving.Count);
        for (int i = 0; i < count; i++)
        {
            Pathfinder.RemoveFootprint(_leaving[i]);
        }

        _leaving.RemoveRange(0, count);
        _depositTurns += count;
    }

    private void WalkLeavingDeposits(IStateWalker walker)
    {
        int count = _leaving.Count;
        walker.Walk(ref count);
        if (walker.IsReading)
        {
            _leaving.Clear();
        }

        for (int i = 0; i < count; i++)
        {
            int id = walker.IsReading ? 0 : _leaving[i].Value;
            walker.Walk(ref id);
            if (walker.IsReading)
            {
                _leaving.Add(new EntityId(id));
            }
        }
    }

    /// <summary>
    /// True when <paramref name="unit"/> may look for a new path this tick because the navmesh changed: everybody looking in one tick is what
    /// makes it long. Whoever has something in their way looks at once all the same.
    /// </summary>
    internal bool IsTurnForNewPath(EntityId unit) => (_tick + unit.Value) % TicksOfNewPaths == 0;
}
