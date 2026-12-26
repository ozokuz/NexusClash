using NexusClash.Simulation.Definitions;

namespace NexusClash.Simulation.Events.Effects;

/// <summary>
/// The winner knows one technology more, without the Goods for it: what it studies already, else the first of its queue, else the dearest that it could begin with. It is one of its own Tier, or the next lower one with
/// anything left. Never does this choose at a fork: that is left to the player.
/// </summary>
/// <param name="Tier">The number of the Tier it is of, whatever Tier the winner has; -1 for the winner's own. One that lacks another technology first is studied to the end, and only waits for that.</param>
/// <param name="Percent">How much of its Knowledge the winner gets. Below 100 the rest and the Goods are still to do.</param>
public sealed record FinishTechnology(int Tier, int Percent) : EventEffect
{
    internal override EventEffect Broken(int percent) => new FinishTechnology(Tier, PartOf(Percent, percent));

    internal override DefinitionId? LessonFor(IEventHost host, SideId side) => host.LessonIn(side, Tier);

    internal override void Apply(IEventHost host, ContestResult result) => host.FinishTechnology(result, Tier, Percent);

    internal override void RequireSane(string owner, MatchModeRecord mode) => Require(mode.Research != null && Tier >= -1 && Percent is >= 1 and <= 100, owner);
}
