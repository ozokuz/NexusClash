using Godot;
using NexusClash.Data;
using NexusClash.Simulation.Buildings;
using NexusClash.Simulation.Definitions;
using NexusClash.Systems.Goods;

namespace NexusClash.Match;

/// <summary>Editor-authored upgrade of a home in a Match mode with people. <see cref="HomeUpgradeRecord"/> has the rule in full.</summary>
[GlobalClass]
public sealed partial class HomeUpgradeDefinition : Resource
{
    [Export] public UpgradeKind Kind { get; set; }

    [Export] public string DisplayName { get; set; } = string.Empty;

    /// <summary>What it does, for the player; its numbers in braces are filled in.</summary>
    [Export(PropertyHint.MultilineText)] public string Description { get; set; } = string.Empty;

    /// <summary>What is brought to the home for it, by Good id.</summary>
    [Export] public Godot.Collections.Dictionary<string, int> Cost { get; set; } = new();

    /// <summary>How long it takes once everything is there, in seconds.</summary>
    [Export] public int Seconds { get; set; }

    /// <summary>For how many more it has room then.</summary>
    [Export] public int Housing { get; set; }

    /// <summary>How many of those who live there stay inside in a Storm.</summary>
    [Export] public int ShelterPlaces { get; set; }

    /// <summary>How many comforts a Side has more, and how many its people expect more, once enough of its homes are made this.</summary>
    [Export] public int ComfortsGiven { get; set; }
    [Export] public int ComfortsExpected { get; set; }

    /// <summary>The <see cref="Description"/> with its numbers.</summary>
    public string Describe() => DataText.Fill(Description, this);

    public HomeUpgradeRecord ToRecord() => new()
    {
        Kind = Kind,
        Cost = AuthoredGoods.ToAmounts(Cost),
        Seconds = Seconds,
        Housing = Housing,
        ShelterPlaces = ShelterPlaces,
        ComfortsGiven = ComfortsGiven,
        ComfortsExpected = ComfortsExpected,
    };
}
