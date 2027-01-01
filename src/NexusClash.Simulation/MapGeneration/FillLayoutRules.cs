using NexusClash.Simulation.Definitions;

namespace NexusClash.Simulation.MapGeneration;

/// <summary>
/// How the generator lays a fill (<see cref="FillRecord"/>) over a finished Map: what stays open, how wide the ways are and how fair it has to be. The same for every
/// world; what the fill is and how much of the Map it covers is the Environment's. Lengths are in metres.
/// </summary>
public sealed record FillLayoutRules
{
    /// <summary>How far round an HQ nothing grows, before it is evened out between the HQs.</summary>
    public required float HqClearing { get; init; }

    /// <summary>By how much one HQ's clearing may get larger or smaller than <see cref="HqClearing"/>, so that all have about as much room to build.</summary>
    public required float HqClearingSpread { get; init; }

    /// <summary>How much ground stays open round the edge of every Deposit of a Cluster.</summary>
    public required float DepositClearing { get; init; }

    /// <summary>How much stays open round the site of a Resource Station beside each Cluster.</summary>
    public required float StationClearing { get; init; }

    /// <summary>How much stays open round every place the Map keeps free, and round what stands in its middle.</summary>
    public required float PlaceClearing { get; init; }

    /// <summary>How much stays open round a Ramp.</summary>
    public required float RampClearing { get; init; }

    /// <summary>How wide the ways between the HQs are, at the narrowest and the widest.</summary>
    public required float WayWidthMin { get; init; }
    public required float WayWidthMax { get; init; }

    /// <summary>How far apart the middles of the two ways between two HQs stay, outside the clearings of the HQs.</summary>
    public required float WayApart { get; init; }

    /// <summary>How much longer than the shortest walk a way between two HQs may be, in percent of it.</summary>
    public required int MostDetourPercent { get; init; }

    /// <summary>How wide the paths to Clusters and other places are.</summary>
    public required float PathWidth { get; init; }

    /// <summary>The radius of a small meadow, and of the larger one.</summary>
    public required float SmallMeadow { get; init; }
    public required float LargeMeadow { get; init; }

    /// <summary>One more small meadow for every so many cells of ground.</summary>
    public required int CellsPerMeadow { get; init; }

    /// <summary>Roughly how wide a wood or an open space between two is. Smaller where little is covered, so that no large open ground stays; a dense fill has little of that anyway.</summary>
    public required int FeatureSize { get; init; }
    public required int DenseFeatureSize { get; init; }

    /// <summary>How much of the fill is thin enough to walk through, in percent.</summary>
    public required int ThinPercent { get; init; }

    /// <summary>An open space without a way out is filled when it has fewer cells than this. A larger one gets a path.</summary>
    public required int LeastPocketCells { get; init; }

    /// <summary>How far the pieces keep from the edge of the Map at most. How far differs from spot to spot, so that they form no row.</summary>
    public required int EdgeInset { get; init; }

    /// <summary>How far beyond the clearing of an HQ its first wood reaches.</summary>
    public required float FirstWood { get; init; }

    /// <summary>How much more easily something grows there, in percent of the whole range between the most open country and the thickest.</summary>
    public required int FirstWoodBonusPercent { get; init; }

    /// <summary>How many pieces a Resource Station near each HQ should have in reach at least, where there is room for them.</summary>
    public required int FirstWoodPieces { get; init; }

    /// <summary>By what share the pieces in reach of a Resource Station at one HQ may fall short of those at another.</summary>
    public required float FirstWoodTolerance { get; init; }

    /// <summary>How near to the edge of the Map a fill that is one mass comes most easily, in cells, and by how much, as <see cref="FirstWoodBonusPercent"/>: it goes on beyond the edge there.</summary>
    public required int EdgeBelt { get; init; }
    public required int EdgeBonusPercent { get; init; }

    /// <summary>One mass of fewer pieces than this is left out: it would stand about like a boulder.</summary>
    public required int LeastMassPieces { get; init; }

    /// <summary>Open ground beside a mass that is narrower than so many cells, and that nothing needs, is closed: from above it would hardly show.</summary>
    public required int NarrowestGap { get; init; }

    /// <summary>How often the fill of one Map is drawn anew before the Map is given up, how often each draw is laid to even out what differs between the HQs, and how many Maps are given up.</summary>
    public required int Draws { get; init; }
    public required int TriesPerDraw { get; init; }
    public required int MostMaps { get; init; }

    /// <summary>
    /// True when one free cell between a cliff and a piece counts as shut where the ways to the places of the Map are compared, as it is for whoever walks there. The Maps of the worlds from before
    /// this rule would move with it, so each layout says it for itself.
    /// </summary>
    public bool MindsLedges { get; init; }

    /// <summary>
    /// How far a side of a fill that is one mass may run along one straight line; 0 to leave the sides as clearings, ways and the country cut them. Bays are bitten into each that runs on for longer, or the mass
    /// bulges there, but never onto ground the layout keeps open. Maps move with it, and a little less of them is covered.
    /// </summary>
    public float LongestStraightSide { get; init; }

    /// <summary>How deep a bay goes and how far a bulge reaches at most, where <see cref="LongestStraightSide"/> asks for them.</summary>
    public float BayDepth { get; init; }

    public int FeatureSizeAt(FillDensity density) => density == FillDensity.Dense ? DenseFeatureSize : FeatureSize;

    /// <summary>True when a fill can be laid with these numbers.</summary>
    public bool IsSound => HqClearing > 0f && HqClearingSpread >= 0f && HqClearingSpread < HqClearing && DepositClearing > 0f && StationClearing >= 0f && PlaceClearing >= 0f && RampClearing >= 0f
        && WayWidthMin >= 2f && WayWidthMax >= WayWidthMin && WayApart >= WayWidthMax && MostDetourPercent >= 100 && PathWidth >= 2f && SmallMeadow > 0f && LargeMeadow >= SmallMeadow
        && CellsPerMeadow > 0 && FeatureSize > 0 && DenseFeatureSize > 0 && ThinPercent is >= 0 and <= 100 && LeastPocketCells >= 0 && EdgeInset >= 0 && FirstWood >= 0f && FirstWoodPieces >= 0 && FirstWoodTolerance is >= 0f and < 1f
        && FirstWoodBonusPercent >= 0 && EdgeBelt >= 0 && EdgeBonusPercent >= 0 && LeastMassPieces >= 0 && NarrowestGap > 0 && Draws > 0 && (LongestStraightSide == 0f || (LongestStraightSide >= 6f && BayDepth >= 3f)) && TriesPerDraw > 0 && MostMaps > 0;
}
