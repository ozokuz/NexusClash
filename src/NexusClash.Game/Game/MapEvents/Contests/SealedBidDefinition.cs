using System;
using Godot;
using NexusClash.Match;
using NexusClash.Simulation.Events;
using NexusClash.Simulation.Events.Contests;
using NexusClash.Simulation.Views;

namespace NexusClash.MapEvents.Contests;

/// <summary>One bids in secret for something sealed. <see cref="SealedBid"/> has the rules in full.</summary>
[GlobalClass]
public sealed partial class SealedBidDefinition : ContestDefinition
{
    [Export] public LotContentDefinition[] Contents { get; set; } = [];

    /// <summary>What each test is called, as a button: "Smell".</summary>
    [Export] public string[] TestNames { get; set; } = [];

    /// <summary>What each test says of what it says yes to: "smells".</summary>
    [Export] public string[] Yes { get; set; } = [];

    /// <summary>What it says of the others: "no smell".</summary>
    [Export] public string[] No { get; set; } = [];

    [Export] public int TestSeconds { get; set; }
    [Export] public int LeastBid { get; set; }

    public override ContestRules ToRecord() => new SealedBid([.. Array.ConvertAll(Contents, content => content.ToRecord())], TestNames.Length, TestSeconds, LeastBid);

    public override string EndText(ContestView contest, MatchConfig config) => contest is SealedBidView { Content: int content } && content < Contents.Length
        ? $"It held {config.Goods.GetDisplayName(new(Contents[content].Good))}, {Prize.Of(Contents[content].Amount, config.PrizePerMille)} of them." : string.Empty;
}
