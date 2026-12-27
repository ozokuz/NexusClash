using NexusClash.Simulation.Definitions;

namespace NexusClash.Simulation.Events.Effects;

/// <summary>Every neutral people hears of it and bears the winner a grudge, as if it had attacked one of them. Nothing where none live.</summary>
public sealed record OffendPeoples : EventEffect
{
    internal override void Apply(IEventHost host, ContestResult result)
    {
        foreach (SideId side in result.Winners)
        {
            host.OffendPeoples(side);
        }
    }

    internal override void RequireSane(string owner, MatchModeRecord mode) => Require(mode.Events?.Open != null, owner);
}
