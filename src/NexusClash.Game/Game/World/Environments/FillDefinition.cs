using System;
using System.Linq;
using Godot;
using NexusClash.Simulation.Buildings;
using NexusClash.Simulation.Definitions;
using NexusClash.World.MapGeneration;
using NexusClash.World.Masses;

namespace NexusClash.World.Environments;

/// <summary>
/// Editor-authored fill of an Environment: what covers a large part of its Maps and closes the way until somebody removes it, such as trees or rocks.
/// <see cref="FillRecord"/> has the rules in full, and docs/environments.md says how to add one.
/// </summary>
[GlobalClass]
public sealed partial class FillDefinition : Resource
{
    /// <summary>What the game and LAN snapshots know it by. No file holds it: Keyframes and Replays hold its place in the list of fills, so that order matters.</summary>
    [Export] public string Id { get; set; } = string.Empty;

    /// <summary>What Match setup calls it, such as "Woods".</summary>
    [Export] public string DisplayName { get; set; } = string.Empty;

    /// <summary>What one of its pieces is called, such as "tree". Texts put an "a" before it, and add an "s" for more.</summary>
    [Export] public string PieceName { get; set; } = string.Empty;

    /// <summary>What its pieces look like. Each takes one of these; without any they look like the Deposits of <see cref="Good"/>, as large as their footprint.</summary>
    [Export] public FillModelDefinition[] Models { get; set; } = [];

    /// <summary>True when every piece stands the way its model was made, such as a dune with its steep side away from the wind; false for a turn by luck.</summary>
    [Export] public bool StandsAsMade { get; set; }

    /// <summary>For pieces that come down during a match: the flat sign of one in its ring, 1 by 1 m; null for a pale shape of the piece itself.</summary>
    [Export] public PackedScene? Mark { get; set; }

    /// <summary>The width and depth of a piece, in cells.</summary>
    [Export(PropertyHint.Range, "1,8")] public int FootprintCells { get; set; } = 3;

    /// <summary>The id of the Good a piece gives. One that gives nothing needs one too.</summary>
    [Export] public string Good { get; set; } = string.Empty;

    [Export] public FillAmountDefinition? Light { get; set; }
    [Export] public FillAmountDefinition? Medium { get; set; }
    [Export] public FillAmountDefinition? Dense { get; set; }

    /// <summary>How dense it is when nobody chose.</summary>
    [Export] public FillDensity UsualDensity { get; set; } = FillDensity.Dense;

    /// <summary>True when its pieces join into one mass without gaps, such as a field of rock.</summary>
    [Export] public bool IsMass { get; set; }

    /// <summary>What it looks like as one mass, in place of <see cref="Models"/>; null for pieces that are drawn one by one.</summary>
    [Export] public MassLook? MassLook { get; set; }

    /// <summary>How the Map generator lays it; null for as it lays any other.</summary>
    [Export] public FillLayoutDefinition? Layout { get; set; }

    /// <summary>Set for one that stands in groups among the pieces of another fill, with a share of 0 at every density; null for any other.</summary>
    [Export] public FillGroupDefinition? Among { get; set; }

    /// <summary>How long one Worker takes to remove a whole piece.</summary>
    [Export] public float SecondsToRemove { get; set; }

    /// <summary>What a piece gives to those who clear it instead of gathering from it; null for the same.</summary>
    [Export] public RoughYieldDefinition? Rough { get; set; }

    /// <summary>True when nobody can clear it: it is in the way for good.</summary>
    [Export] public bool IsFixed { get; set; }

    /// <summary>True when Stations send Workers to it.</summary>
    [Export] public bool IsGathered { get; set; }

    /// <summary>How far from their Station Workers go to it, in metres; 0 for as far as to any other Deposit.</summary>
    [Export] public float StationReach { get; set; }

    /// <summary>True when it takes the place of the Clusters of its Good. Match setup then hides their setting.</summary>
    [Export] public bool ReplacesClusters { get; set; }

    /// <summary>Whether a removed piece comes back.</summary>
    [Export] public FillReturn Returns { get; set; }

    /// <summary>How many seconds that takes at least; 0 for as long as the Match mode says.</summary>
    [Export] public float ReturnSeconds { get; set; }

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

    /// <summary>True for what covers the Maps of a world, and false for what stands only at special places.</summary>
    public bool CoversMap => Dense is { SharePercent: > 0 } || Among != null;

    public FillRecord ToRecord() => new()
    {
        Id = new DefinitionId(Id),
        Good = new DefinitionId(Good),
        FootprintCells = FootprintCells,
        Light = AmountOf(Light, nameof(Light)),
        Medium = AmountOf(Medium, nameof(Medium)),
        Dense = AmountOf(Dense, nameof(Dense)),
        UsualDensity = UsualDensity,
        IsMass = IsMass,
        Layout = Layout?.ToRecord(),
        Among = Among?.ToRecord(),
        SecondsToRemove = SecondsToRemove,
        Rough = Rough?.ToRecord(),
        IsFixed = IsFixed,
        IsGathered = IsGathered,
        StationReach = StationReach,
        ReplacesClusters = ReplacesClusters,
        Returns = Returns,
        ReturnSeconds = ReturnSeconds,
        Covers = CoverDefinition.ToRecords(Covers),
        Height = Height,
        BlocksSight = BlocksSight,
        SightDepth = SightDepth,
    };

    private FillAmountRecord AmountOf(FillAmountDefinition? amount, string density) =>
        amount?.ToRecord() ?? throw new InvalidOperationException($"The fill \"{Id}\" has no {density}.");
}
