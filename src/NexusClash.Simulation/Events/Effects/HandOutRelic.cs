using System.Collections.Generic;
using System.Linq;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Glades;

namespace NexusClash.Simulation.Events.Effects;

/// <summary>Gives the winner one of <paramref name="Relics"/>, drawn by the Event seed out of those nobody has found in this match yet: a Relic is one of a kind. When all are found, <see cref="Otherwise"/> happens.</summary>
public sealed record HandOutRelic(ValueList<BurdenRecord> Relics) : EventEffect
{
    /// <summary>What the winner has when all of them were found.</summary>
    public ValueList<EventEffect> Otherwise { get; init; } = [];

    /// <summary>True when it comes on top of what a Choice is about, so that who breaks in does without. It is none that another Glade of the match hands out as its own.</summary>
    public bool IsExtra { get; init; }

    internal override IEnumerable<EventEffect> WithParts() => Otherwise.SelectMany(part => part.WithParts()).Prepend(this);

    internal override bool IsLostByForce => IsExtra;

    internal override IEnumerable<BurdenRecord> Burdens => Relics;

    internal override IEnumerable<CardRecord> Cards => Relics.SelectMany(relic => relic.Relic?.Powers ?? []).Select(power => power.Plays).OfType<CardRecord>();

    /// <summary>Half of a Relic is a stone.</summary>
    internal override EventEffect? Broken(int percent) => null;

    internal override void Apply(IEventHost host, ContestResult result) => host.HandOutRelic(result, this);

    internal override bool Suits(EconomyRecord economy) => Relics.All(relic => relic.Relic?.Powers.All(power => power.Suits(economy)) != false);

    internal override void RequireSane(string owner, MatchModeRecord mode) => Require(mode.Glades != null && Relics.Count > 0 && Relics.All(relic => relic.IsSane && relic.Relic != null), owner);
}
