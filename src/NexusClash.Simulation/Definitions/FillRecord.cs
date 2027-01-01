using System.Collections.Generic;
using System.Numerics;
using NexusClash.Simulation.Buildings;
using NexusClash.Simulation.MapGeneration;

namespace NexusClash.Simulation.Definitions;

/// <summary>
/// A fill of an <see cref="EnvironmentRecord"/>: what covers a large part of its Maps and closes the way until somebody removes it, such as the
/// trees of a forest or the rocks of a rock field. Each piece is a Deposit (ADR 0049). A rule about a piece asks its fill, never the Good it gives.
/// </summary>
public sealed record FillRecord
{
    /// <summary>What rules, a generated Map and LAN snapshots know it by. Keyframes hold its place in the list of the played mode instead, and Map settings only how dense it is.</summary>
    public required DefinitionId Id { get; init; }

    /// <summary>The Good a piece gives. One that gives nothing names one too, and is as good as any the match has.</summary>
    public required DefinitionId Good { get; init; }

    /// <summary>The width and depth of a piece, in cells of the Build grid.</summary>
    public required int FootprintCells { get; init; }

    /// <summary>How much of a Map it covers and what a piece gives when it is light, medium or dense.</summary>
    public required FillAmountRecord Light { get; init; }
    public required FillAmountRecord Medium { get; init; }
    public required FillAmountRecord Dense { get; init; }

    /// <summary>How dense it is when nobody chose (<see cref="MapGeneration.MapSettings.FillDensity"/>).</summary>
    public required FillDensity UsualDensity { get; init; }

    /// <summary>True when its pieces join into one mass, such as a field of rock: no gap stays between them, and it has no thin parts.</summary>
    public bool IsMass { get; init; }

    /// <summary>How the generator lays it, in place of <see cref="MapGenerationRules.FillLayout"/>; null for as that says.</summary>
    public FillLayoutRules? Layout { get; init; }

    /// <summary>Set for one that has no ground of its own, but takes the place of some pieces of another fill, in groups; null for any other.</summary>
    public FillGroupRecord? Among { get; init; }

    /// <summary>How long one Worker takes to remove a whole piece, however much it gives.</summary>
    public required float SecondsToRemove { get; init; }

    /// <summary>True when Stations send Workers to it. Else nobody takes from it unless told to.</summary>
    public bool IsGathered { get; init; }

    /// <summary>How far from their Station, in metres, Workers go to it; 0 for as far as to any other Deposit (<see cref="MatchRulesRecord.ResourceStationDepositRange"/>).</summary>
    public float StationReach { get; init; }

    /// <summary>True when Maps with it have no Clusters of its <see cref="Good"/>, however many the Map settings ask for.</summary>
    public bool ReplacesClusters { get; init; }

    /// <summary>Whether a piece comes back once it is removed.</summary>
    public FillReturn Returns { get; init; }

    /// <summary>How long that takes at least, in seconds; 0 for as long as the Match mode says (<see cref="DepositGrowthRecord.ReturnSeconds"/>).</summary>
    public float ReturnSeconds { get; init; }

    /// <summary>The cover each grown piece gives while it stands, in place of that of its Good.</summary>
    public ValueList<CoverRecord> Covers { get; init; } = [];

    /// <summary>How high a piece reaches over the ground, in metres, for what strikes out of the sky; 0 for what draws no strike and doesn't burn.</summary>
    public float Height { get; init; }

    /// <summary>True when nobody sees through a closed part of it.</summary>
    public bool BlocksSight { get; init; }

    /// <summary>How many metres of pieces a line of sight goes through before it ends, when it <see cref="BlocksSight"/>. Gaps between them don't count.</summary>
    public float SightDepth { get; init; }

    /// <summary>What a piece gives to those who clear it instead of gathering from it, and how long that takes them; null for the same, as fast.</summary>
    public RoughYieldRecord? Rough { get; init; }

    /// <summary>True when nobody can clear it. It is in the way for good, as a Deposit of a Cluster is.</summary>
    public bool IsFixed { get; init; }

    /// <summary>False for one that is only at special places, a few pieces at a time: those are as good as any other Deposits.</summary>
    public bool CoversMap => Dense.SharePercent > 0 || Among != null;

    /// <summary>Every Good a piece can give.</summary>
    public IEnumerable<DefinitionId> Goods => Rough == null ? [Good] : [Good, Rough.Good];

    /// <summary>How long one Worker takes to clear a whole piece.</summary>
    public float SecondsToClear => Rough?.Seconds ?? SecondsToRemove;

    /// <summary>The ground a piece covers, X by Z in metres.</summary>
    public Vector2 Footprint => new(FootprintCells * BuildGrid.CellSize);

    /// <summary>What becomes of a piece where Deposits grow at all (<see cref="MatchModeRecord.DepositGrowth"/>).</summary>
    public DepositKind Kind => Returns == FillReturn.Never ? DepositKind.Finite : DepositKind.Renewable;

    /// <summary>How long a removed piece takes to come back where Deposits grow as <paramref name="growth"/> says.</summary>
    public float ReturnSecondsIn(DepositGrowthRecord growth) => ReturnSeconds > 0f ? ReturnSeconds : growth.ReturnSeconds;

    public FillAmountRecord At(FillDensity density) => density switch
    {
        FillDensity.Light => Light,
        FillDensity.Medium => Medium,
        _ => Dense,
    };
}

/// <summary>What a fill is like at one density.</summary>
/// <param name="SharePercent">How much of the Map it covers.</param>
/// <param name="Amount">How much of its Good a piece gives, before the Deposit yield Match setting; 0 for one that only stands in the way.</param>
public sealed record FillAmountRecord(int SharePercent, int Amount);

/// <summary>How a fill stands in groups among the pieces of another, such as pines between snowdrifts. Its pieces are as large as those.</summary>
/// <param name="Fill">The fill among whose pieces it stands. That has to be the one that covers the Map.</param>
/// <param name="PerMille">How many of those pieces are its own, in thousandths, with those near the HQs.</param>
/// <param name="Least">How many pieces a group has at least.</param>
/// <param name="Most">How many it has at most.</param>
/// <param name="NearHq">How many pieces the one group near each HQ has, as many at every HQ; 0 for none.</param>
/// <param name="HqReach">Within how many metres of its HQ that group begins. No other group lies within that of any HQ.</param>
public sealed record FillGroupRecord(DefinitionId Fill, int PerMille, int Least, int Most, int NearHq, float HqReach);

/// <summary>What is left of a piece that is broken up rather than worked with care: its own Good is lost.</summary>
/// <param name="Good">What lies there then. It may be the same Good.</param>
/// <param name="PerMille">How much of it, in thousandths of what the piece still held.</param>
/// <param name="Seconds">How long one Worker takes for a whole piece.</param>
public sealed record RoughYieldRecord(DefinitionId Good, int PerMille, float Seconds)
{
    /// <summary>How much lies there instead of <paramref name="held"/> of the piece's own Good: of a little there is at least one.</summary>
    public int AmountOf(int held) => ((held * PerMille) + 999) / 1000;
}

/// <summary>How dense the fill of a Map is.</summary>
public enum FillDensity
{
    Light,
    Medium,
    Dense,
}

/// <summary>Whether a removed piece of a fill comes back.</summary>
public enum FillReturn
{
    /// <summary>Its place stays open.</summary>
    Never,

    /// <summary>It comes back young and small and grows, in a Match mode where Deposits grow. In the others its place stays open.</summary>
    GrowsBack,

    /// <summary>As <see cref="GrowsBack"/>, but only a Storm brings it, such as a snowdrift: its time runs while one is on, and once a shoot is up. Where no Storm comes its place stays open.</summary>
    AfterStorm,
}
