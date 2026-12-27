using NexusClash.Simulation.Definitions;

namespace NexusClash.Simulation.Events.Effects;

/// <summary>What stands in the middle of the Glade makes room for a finished HQ of the winner's Faction, with <paramref name="Homes"/> homes beside it.</summary>
public sealed record FoundBase(int Homes) : EventEffect
{
    internal override EventEffect Broken(int percent) => new FoundBase(PartOf(Homes, percent));

    internal override bool NeedsMiddle => true;

    internal override void Apply(IEventHost host, ContestResult result) => host.FoundBase(result, Homes);

    internal override void RequireSane(string owner, MatchModeRecord mode) => Require(mode.Glades != null && Homes >= 0, owner);
}
