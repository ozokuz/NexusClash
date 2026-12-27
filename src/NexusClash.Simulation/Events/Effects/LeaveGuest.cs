using NexusClash.Simulation.Definitions;

namespace NexusClash.Simulation.Events.Effects;

/// <summary><paramref name="Guest"/> sits on the steps of the winner's HQ and complains, which lowers its mood by <paramref name="MoodSteps"/>, until it has built one more home.</summary>
public sealed record LeaveGuest(DefinitionId Guest, int MoodSteps) : EventEffect
{
    internal override void Apply(IEventHost host, ContestResult result)
    {
        foreach (SideId side in result.Winners)
        {
            host.LeaveGuest(side, Guest, MoodSteps);
        }
    }

    internal override void RequireSane(string owner, MatchModeRecord mode) => Require(MoodSteps >= 1 && mode.People != null, owner);
}
