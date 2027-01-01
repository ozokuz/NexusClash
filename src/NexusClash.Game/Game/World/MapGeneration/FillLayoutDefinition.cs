using Godot;
using NexusClash.Simulation.MapGeneration;

namespace NexusClash.World.MapGeneration;

/// <summary>Editor-authored: how the Map generator lays the fill of a world between everything else. <see cref="FillLayoutRules"/> says what each number is.</summary>
[GlobalClass]
public sealed partial class FillLayoutDefinition : Resource
{
    [Export] public float HqClearing { get; set; }
    [Export] public float HqClearingSpread { get; set; }
    [Export] public float DepositClearing { get; set; }
    [Export] public float StationClearing { get; set; }
    [Export] public float PlaceClearing { get; set; }
    [Export] public float RampClearing { get; set; }
    [Export] public float WayWidthMin { get; set; }
    [Export] public float WayWidthMax { get; set; }
    [Export] public float WayApart { get; set; }
    [Export] public int MostDetourPercent { get; set; }
    [Export] public float PathWidth { get; set; }
    [Export] public float SmallMeadow { get; set; }
    [Export] public float LargeMeadow { get; set; }
    [Export] public int CellsPerMeadow { get; set; }
    [Export] public int FeatureSize { get; set; }
    [Export] public int DenseFeatureSize { get; set; }
    [Export] public int ThinPercent { get; set; }
    [Export] public int LeastPocketCells { get; set; }
    [Export] public int EdgeInset { get; set; }
    [Export] public float FirstWood { get; set; }
    [Export] public int FirstWoodBonusPercent { get; set; }
    [Export] public int FirstWoodPieces { get; set; }
    [Export] public float FirstWoodTolerance { get; set; }
    [Export] public int EdgeBelt { get; set; }
    [Export] public int EdgeBonusPercent { get; set; }
    [Export] public int LeastMassPieces { get; set; }
    [Export] public int NarrowestGap { get; set; }
    [Export] public int Draws { get; set; }
    [Export] public int TriesPerDraw { get; set; }
    [Export] public int MostMaps { get; set; }
    [Export] public bool MindsLedges { get; set; }
    [Export] public float LongestStraightSide { get; set; }
    [Export] public float BayDepth { get; set; }

    public FillLayoutRules ToRecord() => new()
    {
        HqClearing = HqClearing,
        HqClearingSpread = HqClearingSpread,
        DepositClearing = DepositClearing,
        StationClearing = StationClearing,
        PlaceClearing = PlaceClearing,
        RampClearing = RampClearing,
        WayWidthMin = WayWidthMin,
        WayWidthMax = WayWidthMax,
        WayApart = WayApart,
        MostDetourPercent = MostDetourPercent,
        PathWidth = PathWidth,
        SmallMeadow = SmallMeadow,
        LargeMeadow = LargeMeadow,
        CellsPerMeadow = CellsPerMeadow,
        FeatureSize = FeatureSize,
        DenseFeatureSize = DenseFeatureSize,
        ThinPercent = ThinPercent,
        LeastPocketCells = LeastPocketCells,
        EdgeInset = EdgeInset,
        FirstWood = FirstWood,
        FirstWoodBonusPercent = FirstWoodBonusPercent,
        FirstWoodPieces = FirstWoodPieces,
        FirstWoodTolerance = FirstWoodTolerance,
        EdgeBelt = EdgeBelt,
        EdgeBonusPercent = EdgeBonusPercent,
        LeastMassPieces = LeastMassPieces,
        NarrowestGap = NarrowestGap,
        Draws = Draws,
        TriesPerDraw = TriesPerDraw,
        MostMaps = MostMaps,
        MindsLedges = MindsLedges,
        LongestStraightSide = LongestStraightSide,
        BayDepth = BayDepth,
    };
}
