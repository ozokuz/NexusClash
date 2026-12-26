using Godot;
using NexusClash.Data;
using NexusClash.Simulation.Definitions;
using NexusClash.Systems.Goods;

namespace NexusClash.Research;

/// <summary>What a building to study in can be made in place. <see cref="GreatStudyRecord"/> has it in full.</summary>
[GlobalClass]
public sealed partial class GreatStudyDefinition : Resource
{
    [Export] public string DisplayName { get; set; } = string.Empty;

    /// <summary>What it is and does then, with its numbers in braces.</summary>
    [Export(PropertyHint.MultilineText)] public string Description { get; set; } = string.Empty;

    [Export] public Godot.Collections.Dictionary<string, int> Cost { get; set; } = [];

    /// <summary>How long nobody studies there for it.</summary>
    [Export] public int Seconds { get; set; }

    [Export] public float KnowledgePerMinute { get; set; }
    [Export] public int Places { get; set; }

    /// <summary>How many technologies are studied there at once.</summary>
    [Export] public int Desks { get; set; }

    /// <summary>How long one comfort lasts its crew while they study.</summary>
    [Export] public int ComfortSeconds { get; set; }

    /// <summary>How fast they learn without one, in thousandths.</summary>
    [Export] public int DullPerMille { get; set; }

    public string Describe() => DataText.Fill(Description, this);

    public GreatStudyRecord ToRecord() => new()
    {
        Cost = AuthoredGoods.ToAmounts(Cost),
        Seconds = Seconds,
        KnowledgePerMinute = KnowledgePerMinute,
        Places = Places,
        Desks = Desks,
        ComfortSeconds = ComfortSeconds,
        DullPerMille = DullPerMille,
    };
}
