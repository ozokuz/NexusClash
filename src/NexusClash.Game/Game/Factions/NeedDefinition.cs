using Godot;
using NexusClash.Data;
using NexusClash.Simulation.Definitions;
using NexusClash.Systems.Goods;

namespace NexusClash.Factions;

/// <summary>Editor-authored thing the Units of a Faction want, with its words for the player. <see cref="NeedRecord"/> has the rules in full.</summary>
[GlobalClass]
public sealed partial class NeedDefinition : Resource
{
    [Export] public NeedKind Kind { get; set; }

    /// <summary>What it says while some go without; <c>{Have}</c>, <c>{Want}</c> and <c>{Missing}</c> are filled in.</summary>
    [Export] public string MissingText { get; set; } = string.Empty;

    /// <summary>What a Tier that asks for it says, as the end of a list: "a dry place for every Robot".</summary>
    [Export] public string TierText { get; set; } = string.Empty;

    /// <summary>What a Unit uses each time, by Good id; the first is the best. Empty for a kind that takes no Goods.</summary>
    [Export] public Godot.Collections.Dictionary<string, int> Choices { get; set; } = new();

    /// <summary>The id of the Tier from which on they want it; empty for from the start.</summary>
    [Export] public string FromTier { get; set; } = string.Empty;

    /// <summary>How long one of the Goods lasts, in seconds.</summary>
    [Export] public int Seconds { get; set; }

    /// <summary>How long after that a Unit counts as going without, in seconds.</summary>
    [Export] public int GraceSeconds { get; set; }

    /// <summary>With how much of that time left a Unit takes the next one where it happens to be, in percent.</summary>
    [Export(PropertyHint.Range, "0,100,1")] public int EarlyPercent { get; set; }

    /// <summary>From what share of its Units that go without the mood is a step lower, in percent; 0 for from the first one on.</summary>
    [Export(PropertyHint.Range, "0,100,1")] public int MissingPercent { get; set; }

    /// <summary>On when each whole Weather cycle without costs one step more.</summary>
    [Export] public bool AddsUp { get; set; }

    /// <summary>On for something nobody is happier for having: only going without counts.</summary>
    [Export] public bool IsTakenForGranted { get; set; }

    public NeedRecord ToRecord() => new(Kind)
    {
        Choices = [.. AuthoredGoods.ToAmounts(Choices)],
        FromTier = AuthoredGoods.ToOptionalId(FromTier),
        Seconds = Seconds,
        GraceSeconds = GraceSeconds,
        EarlyPercent = EarlyPercent,
        MissingPercent = MissingPercent,
        AddsUp = AddsUp,
        IsTakenForGranted = IsTakenForGranted,
    };
}
