using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Glades;

namespace NexusClash.Simulation.Events.Effects;

/// <summary>The winner sees the whole Stockpile of <paramref name="Whose"/> for the rest of the match. Nobody is told.</summary>
public sealed record ReadRivalBooks(Whose Whose) : EventEffect
{
    internal override void Apply(IEventHost host, ContestResult result) => host.ReadRivalBooks(result, Whose);

    internal override void RequireSane(string owner, MatchModeRecord mode) => Require(mode.Glades != null && Whose is Whose.WinnersRival or Whose.OpenersRival, owner);
}
