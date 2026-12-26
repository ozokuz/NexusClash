using Godot;
using NexusClash.Data;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Glades;
using NexusClash.Systems.Goods;

namespace NexusClash.Glades;

/// <summary>Editor-authored thing out of a Glade that takes both arms to carry. <see cref="BurdenRecord"/> has the rules in full.</summary>
[GlobalClass]
public sealed partial class BurdenDefinition : Resource
{
    [Export] public string Id { get; set; } = string.Empty;
    [Export] public string DisplayName { get; set; } = string.Empty;

    /// <summary>What it is good for, with its numbers as <see cref="DataText"/> says.</summary>
    [Export] public string Description { get; set; } = string.Empty;

    /// <summary>What the button says that uses it.</summary>
    [Export] public string UseText { get; set; } = string.Empty;

    /// <summary>The share of its pace its carrier has left.</summary>
    [Export(PropertyHint.Range, "0.1,1,0.05")] public float Pace { get; set; } = 0.5f;

    /// <summary>The Goods it gives when it is used at home, by Good id.</summary>
    [Export] public Godot.Collections.Dictionary<string, int> Gives { get; set; } = new();

    /// <summary>The id of the Unit that comes out of it at home; empty for none.</summary>
    [Export] public string Hatches { get; set; } = string.Empty;

    /// <summary>After how many Weather cycles.</summary>
    [Export] public int HatchCycles { get; set; } = 1;

    /// <summary>The id of the building it becomes at home; empty for none.</summary>
    [Export] public string Becomes { get; set; } = string.Empty;

    /// <summary>What it does as a Relic; null when it is none.</summary>
    [Export] public RelicDefinition? Relic { get; set; }
    [Export] public PackedScene? Scene { get; set; }

    public string Describe() => DataText.Fill(Description, this);

    public BurdenRecord ToRecord() => new(new DefinitionId(Id))
    {
        PacePerMille = (int)(Pace * 1000f),
        Gives = AuthoredGoods.ToAmounts(Gives),
        Hatches = Hatches.Length > 0 ? new DefinitionId(Hatches) : null,
        HatchCycles = HatchCycles,
        Becomes = Becomes.Length > 0 ? new DefinitionId(Becomes) : null,
        Relic = Relic?.ToRecord(),
    };
}
