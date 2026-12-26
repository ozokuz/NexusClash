using System.Numerics;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Movement;
using NexusClash.Simulation.Units;

namespace NexusClash.Simulation.Matches;

/// <summary>The goal <see cref="NeutralGoalKind.Return"/>: it waits where it is and sets off just in time to be at its post when it is due.</summary>
public sealed partial class Match
{
    /// <summary>How much earlier it sets off than the way takes, as something may be in it, in seconds.</summary>
    private const int EarlySeconds = 3;

    private void TickReturn(UnitState unit, NeutralState state)
    {
        if (state.Step == 0)
        {
            // Worked out once: from then on the step is the tick it leaves in.
            float way = TryValidateDestination(unit.Id, state.Post, out _, out Vector3[]? path) && path != null ? PathLength(unit.Position, path) : UnitMover.FlatDistance(unit.Position, state.Post);
            state.Step = (int)SimMath.Max(1L, state.Goal.DueAt - TicksOf(EarlySeconds) - (long)SimMath.Ceiling(way / SimMath.Max(0.1f, PaceOf(unit)) * TickRate.TicksPerSecond));
        }

        if (_tick >= state.Step)
        {
            WalkTo(unit, state, state.Post);
        }
    }
}
