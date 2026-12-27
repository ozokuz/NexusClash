using NexusClash.Simulation.Definitions;

namespace NexusClash.Simulation.Events.Effects;

/// <summary>Gives the winner what its own Faction opens a match with, at <paramref name="PerMille"/> thousandths of it.</summary>
public sealed record GiveHomeGoods(int PerMille) : EventEffect
{
    internal override EventEffect Broken(int percent) => new GiveHomeGoods(PartOf(PerMille, percent));

    internal override void Apply(IEventHost host, ContestResult result) => host.GiveHomeGoods(result, PerMille);

    internal override void RequireSane(string owner, MatchModeRecord mode) => Require(PerMille >= 1, owner);
}
