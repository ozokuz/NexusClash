using Godot;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Goods;
using NexusClash.Simulation.Victory;

namespace NexusClash.Match;

/// <summary>Editor-authored Match mode: how Match setup shows it, and the rules a match in it is played by.</summary>
[GlobalClass]
public sealed partial class MatchModeDefinition : Resource
{
    /// <summary>The stable id Match settings, presets and Replays name it by.</summary>
    [Export] public string Id { get; set; } = string.Empty;

    [Export] public string DisplayName { get; set; } = string.Empty;

    /// <summary>What a match in it is like, in one sentence.</summary>
    [Export(PropertyHint.MultilineText)] public string Description { get; set; } = string.Empty;

    /// <summary>True once it can really be played: Match setup lists it. The debug menu starts the others.</summary>
    [Export] public bool Offered { get; set; }

    /// <summary>The rule that decides Defeat and the match's end.</summary>
    [Export] public VictoryRuleKind Victory { get; set; }

    /// <summary>Where the Goods of a Side are held and how they get to where they are used.</summary>
    [Export] public LogisticsKind Logistics { get; set; }

    /// <summary>How long a factory stands still after an order to switch to another of its recipes.</summary>
    [Export] public float RecipeSwitchSeconds { get; set; }

    /// <summary>How living Deposits grow back and steady ones give; null when every Deposit runs out.</summary>
    [Export] public DepositGrowthDefinition? DepositGrowth { get; set; }

    public MatchModeRecord ToRecord() => new()
    {
        Id = new DefinitionId(Id),
        Victory = Victory,
        Logistics = Logistics,
        RecipeSwitchSeconds = RecipeSwitchSeconds,
        DepositGrowth = DepositGrowth?.ToRecord(),
    };
}
