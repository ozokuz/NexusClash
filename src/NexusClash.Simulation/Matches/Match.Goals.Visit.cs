using NexusClash.Simulation.Buildings;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Units;

namespace NexusClash.Simulation.Matches;

/// <summary>
/// The goal <see cref="NeutralGoalKind.Visit"/>: it goes to a place, stays there for a while, and goes. The buildings near it stand still while it is there.
/// </summary>
public sealed partial class Match
{
    // How far a visit is.
    private const int VisitStays = 1;
    private const int VisitGoes = 2;
    private const int VisitDone = 3;

    private void TickVisit(UnitState unit, NeutralState state)
    {
        switch (state.Step)
        {
            case 0:
                if (WalkTo(unit, state, state.Goal.Points[0]) != GoalWalk.Walking)
                {
                    state.Step = VisitStays;
                    state.PauseLeft = state.Goal.StaySeconds;
                }

                break;
            case VisitStays:
                state.PauseLeft -= TickRate.TickSeconds;
                if (state.PauseLeft <= 0f)
                {
                    state.Step = VisitGoes;
                }
                else if (state.Goal.Radius > 0f)
                {
                    HoldUpNear(unit, state.Goal.Radius);
                }

                break;
            case VisitGoes:
                if (WalkTo(unit, state, state.Goal.Points[1]) != GoalWalk.Walking)
                {
                    state.Step = VisitDone;
                }

                break;
        }
    }

    private void HoldUpNear(UnitState unit, float radius)
    {
        if ((_tick + unit.Id.Value) % (TickRate.TicksPerSecond / 2) != 0)
        {
            return;
        }

        foreach (BuildingState building in _buildings)
        {
            if (building.Side != SideId.Neutral && building.IsAlive && DistanceToEdge(building, unit.Position) <= radius)
            {
                HoldUp(building.Id, _tick + TickRate.TicksPerSecond);
            }
        }
    }
}
