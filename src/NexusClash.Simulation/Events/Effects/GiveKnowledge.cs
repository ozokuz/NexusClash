using NexusClash.Simulation.Definitions;

namespace NexusClash.Simulation.Events.Effects;

/// <summary>The winner gets <paramref name="Knowledge"/> at once: what it studies gets it first, then what it would study next, and the rest goes into its Archive Vault. When two share, each gets its half.</summary>
public sealed record GiveKnowledge(int Knowledge) : EventEffect
{
    internal override EventEffect Broken(int percent) => new GiveKnowledge(PartOf(Knowledge, percent));

    internal override void Apply(IEventHost host, ContestResult result) => host.GiveKnowledge(result, Knowledge);

    internal override void RequireSane(string owner, MatchModeRecord mode) => Require(mode.Research != null && Knowledge >= 1, owner);
}
