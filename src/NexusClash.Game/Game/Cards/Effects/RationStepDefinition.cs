using Godot;
using NexusClash.Simulation.Definitions;

namespace NexusClash.Cards.Effects;

/// <summary>Editor-authored step of rations; <see cref="RationStepRecord"/> has the rules.</summary>
[GlobalClass]
public sealed partial class RationStepDefinition : Resource
{
    [Export] public string DisplayName { get; set; } = string.Empty;

    /// <summary>What it does for those who eat, for the button that chooses it.</summary>
    [Export(PropertyHint.MultilineText)] public string Description { get; set; } = string.Empty;

    /// <summary>The same for those who charge.</summary>
    [Export(PropertyHint.MultilineText)] public string ChargeDescription { get; set; } = string.Empty;

    /// <summary>How fast a meal is used up, and how much power a pad takes, in thousandths of the usual.</summary>
    [Export] public int UsePerMille { get; set; } = 1000;

    /// <summary>How fast a pad fills a battery.</summary>
    [Export] public int ChargePerMille { get; set; } = 1000;

    /// <summary>How far it does.</summary>
    [Export] public int FullPerMille { get; set; } = 1000;

    /// <summary>How many steps the mood moves.</summary>
    [Export] public int Mood { get; set; }

    public RationStepRecord ToRecord() => new() { UsePerMille = UsePerMille, ChargePerMille = ChargePerMille, FullPerMille = FullPerMille, Mood = Mood };
}
