using NexusClash.Simulation.Definitions;

namespace NexusClash.Simulation.Events.Effects;

/// <summary>People of the kind <paramref name="People"/> never talk to the winner again: no Choice that needs them is open to it (<see cref="Glades.GladeChoiceRecord.TalksTo"/>).</summary>
public sealed record TurnAwayPeople(DefinitionId People) : EventEffect
{
    internal override void Apply(IEventHost host, ContestResult result)
    {
        foreach (SideId side in result.Winners)
        {
            host.TurnAway(side, People);
        }
    }

    internal override void RequireSane(string owner, MatchModeRecord mode) => Require(mode.Glades != null, owner);
}
