using System;
using System.Linq;
using Godot;
using NexusClash.Simulation.Buildings;
using NexusClash.Simulation.Definitions;

namespace NexusClash.World.Environments;

/// <summary>
/// Editor-authored fill of an Environment: what covers a large part of its Maps and closes the way until somebody removes it, such as trees or rocks.
/// <see cref="FillRecord"/> has the rules in full, and docs/environments.md says how to add one.
/// </summary>
[GlobalClass]
public sealed partial class FillDefinition : Resource
{
    /// <summary>Saved in Map presets, so it never changes.</summary>
    [Export] public string Id { get; set; } = string.Empty;

    /// <summary>What Match setup calls it, such as "Woods".</summary>
    [Export] public string DisplayName { get; set; } = string.Empty;

    /// <summary>What one of its pieces is called, such as "tree". Texts add an "s" for more.</summary>
    [Export] public string PieceName { get; set; } = string.Empty;

    /// <summary>What its pieces look like. Each takes one of these; without any they look like the Deposits of <see cref="Good"/>, as large as their footprint.</summary>
    [Export] public FillModelDefinition[] Models { get; set; } = [];

    /// <summary>The width and depth of a piece, in cells.</summary>
    [Export(PropertyHint.Range, "1,8")] public int FootprintCells { get; set; } = 3;

    /// <summary>The id of the Good a piece gives. One that gives nothing needs one too.</summary>
    [Export] public string Good { get; set; } = string.Empty;

    [Export] public FillAmountDefinition? Light { get; set; }
    [Export] public FillAmountDefinition? Medium { get; set; }
    [Export] public FillAmountDefinition? Dense { get; set; }

    /// <summary>How dense it is when nobody chose.</summary>
    [Export] public FillDensity UsualDensity { get; set; } = FillDensity.Dense;

    /// <summary>How long one Worker takes to remove a whole piece.</summary>
    [Export] public float SecondsToRemove { get; set; }

    /// <summary>True when Stations send Workers to it.</summary>
    [Export] public bool IsGathered { get; set; }

    /// <summary>How far from their Station Workers go to it, in metres; 0 for as far as to any other Deposit.</summary>
    [Export] public float StationReach { get; set; }

    /// <summary>True when it takes the place of the Clusters of its Good. Match setup then hides their setting.</summary>
    [Export] public bool ReplacesClusters { get; set; }

    /// <summary>Whether a removed piece comes back.</summary>
    [Export] public FillReturn Returns { get; set; }

    /// <summary>The cover each piece gives, in place of that of its Good.</summary>
    [Export] public CoverDefinition[] Covers { get; set; } = [];

    /// <summary>How high it reaches for Lightning, in metres; 0 for what draws none and doesn't burn.</summary>
    [Export] public float Height { get; set; }

    /// <summary>True when nobody sees through a closed part of it.</summary>
    [Export] public bool BlocksSight { get; set; }

    /// <summary>How many metres of pieces a Unit sees through then. Gaps between them don't count.</summary>
    [Export] public float SightDepth { get; set; }

    /// <summary>The width and depth of a piece, in metres.</summary>
    public Vector2 FootprintSize => Vector2.One * (FootprintCells * BuildGrid.CellSize);

    public static ValueList<FillRecord> ToRecords(FillDefinition[] fills) => [.. fills.Select(fill => fill.ToRecord())];

    public FillRecord ToRecord() => new()
    {
        Id = new DefinitionId(Id),
        Good = new DefinitionId(Good),
        FootprintCells = FootprintCells,
        Light = AmountOf(Light, nameof(Light)),
        Medium = AmountOf(Medium, nameof(Medium)),
        Dense = AmountOf(Dense, nameof(Dense)),
        UsualDensity = UsualDensity,
        SecondsToRemove = SecondsToRemove,
        IsGathered = IsGathered,
        StationReach = StationReach,
        ReplacesClusters = ReplacesClusters,
        Returns = Returns,
        Covers = CoverDefinition.ToRecords(Covers),
        Height = Height,
        BlocksSight = BlocksSight,
        SightDepth = SightDepth,
    };

    private FillAmountRecord AmountOf(FillAmountDefinition? amount, string density) =>
        amount?.ToRecord() ?? throw new InvalidOperationException($"The fill \"{Id}\" has no {density}.");
}
