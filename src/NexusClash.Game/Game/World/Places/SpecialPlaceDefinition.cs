using Godot;
using NexusClash.Simulation.Definitions;
using NexusClash.Systems.Goods;

namespace NexusClash.World.Places;

/// <summary>Editor-authored: a place of a world that is worth moving for, as <see cref="SpecialPlaceRecord"/> says. docs/environments.md says how to add one.</summary>
[GlobalClass]
public sealed partial class SpecialPlaceDefinition : Resource
{
    [Export] public string Id { get; set; } = string.Empty;

    /// <summary>What players know it by, such as "Petrified Grove".</summary>
    [Export] public string DisplayName { get; set; } = string.Empty;

    /// <summary>What it gives and what the catch is, for its tooltip and the Field Guide.</summary>
    [Export(PropertyHint.MultilineText)] public string Description { get; set; } = string.Empty;

    /// <summary>The mark on the Minimap for every Side that has seen it.</summary>
    [Export] public Texture2D? Icon { get; set; }

    /// <summary>The id of the fill its pieces are of: one of the world's fills after the first.</summary>
    [Export] public string Fill { get; set; } = string.Empty;
    [Export] public int Pieces { get; set; } = 1;

    /// <summary>The id of another of those fills that stands round them, and how many pieces of it; empty for nothing.</summary>
    [Export] public string RoundFill { get; set; } = string.Empty;
    [Export] public int RoundPieces { get; set; }

    /// <summary>How many of it a Map has for each two Sides.</summary>
    [Export] public int PerTwoSides { get; set; } = 1;

    /// <summary>The least way from it to an HQ, in metres.</summary>
    [Export] public float ClearOfHq { get; set; }

    /// <summary>Within how many metres of its middle it keeps the ground free of what covers the Map, as a hot spring melts snow; 0 where it has to find open ground.</summary>
    [Export] public float ClearsWithin { get; set; }

    /// <summary>The id of the Unit that may wake when somebody works there with care; empty for none.</summary>
    [ExportGroup("Guard")]
    [Export] public string GuardUnit { get; set; } = string.Empty;
    [Export(PropertyHint.Range, "0,100")] public int GuardChancePercent { get; set; }
    [Export] public float GuardRadius { get; set; }
    [Export] public float GuardReach { get; set; }

    /// <summary>What is inside for those who took all of it apart with care, by Good id.</summary>
    [ExportGroup("Find")]
    [Export] public Godot.Collections.Dictionary<string, int> Find { get; set; } = new();
    [Export] public float FindSeconds { get; set; }

    public SpecialPlaceRecord ToRecord() => new()
    {
        Id = new DefinitionId(Id),
        Fill = new DefinitionId(Fill),
        Pieces = Pieces,
        RoundFill = AuthoredGoods.ToOptionalId(RoundFill),
        RoundPieces = RoundPieces,
        PerTwoSides = PerTwoSides,
        ClearOfHq = ClearOfHq,
        ClearsWithin = ClearsWithin,
        Guard = GuardUnit.Length > 0 ? new PlaceGuardRecord(new DefinitionId(GuardUnit), GuardChancePercent, GuardRadius, GuardReach) : null,
        Find = AuthoredGoods.ToAmounts(Find),
        FindSeconds = FindSeconds,
    };
}
