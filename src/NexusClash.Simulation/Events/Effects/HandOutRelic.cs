using System.Collections.Generic;
using System.Linq;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Glades;

namespace NexusClash.Simulation.Events.Effects;

/// <summary>Gives the winner one of <paramref name="Relics"/>, drawn by the Event seed out of those nobody has found in this match yet: a Relic is one of a kind. When all are found there is nothing.</summary>
public sealed record HandOutRelic(ValueList<BurdenRecord> Relics) : EventEffect
{
    internal override IEnumerable<BurdenRecord> Burdens => Relics;

    internal override IEnumerable<CardRecord> Cards => Relics.SelectMany(relic => relic.Relic?.Powers ?? []).Select(power => power.Plays).OfType<CardRecord>();

    /// <summary>Half of a Relic is a stone.</summary>
    internal override EventEffect? Broken(int percent) => null;

    internal override void Apply(IEventHost host, ContestResult result) => host.HandOutRelic(result, Relics);

    internal override bool Suits(EconomyRecord economy) => Relics.All(relic => relic.Relic?.Powers.All(power => power.Suits(economy)) != false);

    internal override void RequireSane(string owner, MatchModeRecord mode) => Require(mode.Glades != null && Relics.Count > 0 && Relics.All(relic => relic.IsSane && relic.Relic != null), owner);
}
