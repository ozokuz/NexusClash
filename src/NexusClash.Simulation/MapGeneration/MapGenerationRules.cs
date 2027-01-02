using System;
using System.Collections.Generic;
using System.Linq;

using System.Numerics;
using NexusClash.Simulation.Definitions;

namespace NexusClash.Simulation.MapGeneration;

/// <summary>How many Deposits one Cluster of a Raw resource holds.</summary>
public readonly record struct DepositCountRange(int Min, int Max);

/// <summary>
/// Everything the generator needs besides the Map settings and seed: a plain snapshot of the Map
/// generator tuning authored in match_rules.tres (<see cref="MapGenerationDefinition"/>), plus the
/// footprints and reaches from the catalogs and match rules. The values have no defaults here:
/// match_rules.tres is their one authority, so a caller can't generate from half-made rules, and
/// <see cref="MapGenerator"/> refuses rules that can't make a Map (<see cref="Problem"/>).
/// </summary>
public sealed record MapGenerationRules
{
    /// <summary>How many attempts (the Map seed, then seeds derived from it) before giving up.</summary>
    public required int RetryBudget { get; init; }

    /// <summary>How many times as many attempts there are once a fill has turned a Map down.</summary>
    public required int TriesWithFill { get; init; }

    public required int MinMapSide { get; init; }
    public required int MaxMapSide { get; init; }

    // ---- Outline ----

    /// <summary>Outline: the narrowest an Hourglass waist is, as a share of the full width (drawn between min and max).</summary>
    public required double HourglassWaistMin { get; init; }
    public required double HourglassWaistMax { get; init; }

    /// <summary>Outline: how many wobbles shape an Irregular edge.</summary>
    public required int IrregularHarmonics { get; init; }

    /// <summary>Outline: how far each Irregular wobble pushes the edge, as a share of the radius (drawn between min and max).</summary>
    public required double IrregularWobbleMin { get; init; }
    public required double IrregularWobbleMax { get; init; }

    /// <summary>Outline: the least radius of an Irregular Map, as a share of its half-size.</summary>
    public required double IrregularMinRadius { get; init; }

    // ---- HQs ----

    /// <summary>The least distance in metres from an HQ centre to the Map edge.</summary>
    public required float HqEdgeInset { get; init; }

    /// <summary>The shortest allowed ground path between the two HQs, in metres.</summary>
    public required float MinHqGroundDistance { get; init; }

    public required Vector2 HqFootprint { get; init; }

    /// <summary>
    /// How close to a Deposit's or HQ's edge a Worker must stand to use it, in metres (the
    /// Worker's interaction reach, from the Unit catalog).
    /// </summary>
    public required float InteractionReach { get; init; }

    /// <summary>The largest Resource Station footprint, in metres (from the building catalog).</summary>
    public required Vector2 StationFootprint { get; init; }

    /// <summary>How far from a Resource Station's centre its Deposits may stand, in metres (from the match rules).</summary>
    public required float StationReach { get; init; }

    /// <summary>HQ sites at least this share of the farthest separation count as "nearly farthest" and are picked among at random.</summary>
    public required float HqNearlyFarthestShare { get; init; }

    /// <summary>On elevated Maps, HQ separation counts a ground path as at most this percentage of the straight line.</summary>
    public required int ElevatedHqDetourCapPercent { get; init; }

    /// <summary>On elevated Maps, HQ sites at least this share of the buildable-area radius from any Cliff are tried first.</summary>
    public required float RoomyHqSiteShare { get; init; }

    /// <summary>The least distance from an HQ centre to a Cliff, a Ramp or unwalkable ground, in metres.</summary>
    public required float HqFlatClearance { get; init; }

    /// <summary>In 2v2 allied HQs stand at least this far apart by ground, in metres, so each has room to build.</summary>
    public required float MinAllyHqGroundDistance { get; init; }

    /// <summary>A Square, Rectangle or Round Map for four Sides (2v2 or FFA-4) needs at least this Width and Depth, in metres.</summary>
    public required int MinFourSideMapSide { get; init; }

    /// <summary>An Hourglass or Irregular Map for four Sides needs at least this Width and Depth, in metres: its outline loses more ground.</summary>
    public required int MinFourSideOutlinedMapSide { get; init; }

    /// <summary>
    /// Fairness: each Side's ground path to its nearest enemy HQ may fall short of the longest such
    /// path by this fraction. Always met with two Sides.
    /// </summary>
    public required float EnemyHqDistanceTolerance { get; init; }

    /// <summary>The match's Format: the generator places one HQ per Side and keeps a Team's HQs together.</summary>
    public MatchFormat Format { get; init; } = MatchFormat.OneVsOne;

    /// <summary>How many HQs to place: one per Side of <see cref="Format"/>.</summary>
    public int HqCount => MatchFormats.SideCount(Format);

    /// <summary>How much of the ground a Map has for two Sides each further Side adds, in percent; 0 where a Map is as big for four as for two.</summary>
    public int GroundPerMoreSidePercent { get; init; }

    /// <summary>The places Maps keep free for what the match puts on them; none in a mode that needs none.</summary>
    public ValueList<PlaceSetRules> Reserved { get; init; } = [];

    /// <summary>The Ramp that begins the match closed; null in a mode that opens none.</summary>
    public ClosedRampRules? ClosedRamp { get; init; }

    /// <summary>The room in the middle of the Map that whatever else is kept free must leave; null when nothing stands there.</summary>
    public MiddleRoomRules? MiddleRoom { get; init; }

    /// <summary>The layout of Maps whose low ground a clock closes, that of the Environment; null for Maps without such ground.</summary>
    public TimedLandRules? TimedLand { get; init; }

    /// <summary>What covers Maps between everything else, that of the Environment; null for open country.</summary>
    public FillRecord? Fill { get; init; }

    /// <summary>The fills that stand in groups among the pieces of <see cref="Fill"/>.</summary>
    public ValueList<FillRecord> FillGroups { get; init; } = [];

    /// <summary>The frozen water that lies where some of its pieces would be; null for none.</summary>
    public FrozenWaterRecord? Water { get; init; }

    /// <summary>How a <see cref="Fill"/> is laid.</summary>
    public required FillLayoutRules FillLayout { get; init; }

    // ---- Clusters ----

    /// <summary>Starter Clusters sit this far from their HQ by ground path, in metres.</summary>
    public required float StarterClusterMinDistance { get; init; }
    public required float StarterClusterMaxDistance { get; init; }

    /// <summary>The least distance between two Cluster centres, in metres.</summary>
    public required float ClusterSpacing { get; init; }

    /// <summary>The least distance from a Cluster centre to an HQ centre, in metres.</summary>
    public required float ClusterHqClearance { get; init; }

    /// <summary>The least distance from a Cluster centre to the Map edge, in metres.</summary>
    public required float ClusterEdgeInset { get; init; }

    /// <summary>The most Elevation levels the Environment allows.</summary>
    public int MaxElevationLevels { get; init; } = MapSettings.MaxElevationLevels;

    /// <summary>
    /// The Raw resources Maps have Clusters of, those of the Environment. Their order is the order the generator draws their
    /// Clusters in, so reordering them changes every Map.
    /// </summary>
    public required ValueList<RawResourceRules> RawResources { get; init; }

    /// <summary>The least distance between two Deposits of one Cluster, in metres.</summary>
    public required float DepositSpacingInCluster { get; init; }

    /// <summary>
    /// The solid footprint of a Cluster's Deposit (X × Z, in metres), which Units walk around. A piece of a fill has its own (<see cref="FillRecord.Footprint"/>). Matches the
    /// Deposit scene's footprint, which carves the navmesh.
    /// </summary>
    public required Vector2 DepositFootprint { get; init; }

    /// <summary>How far each next Deposit of a Cluster steps from one already placed, in metres (drawn between min and max).</summary>
    public required float DepositStepMin { get; init; }
    public required float DepositStepMax { get; init; }

    /// <summary>The least distance between Deposits of different Clusters, in metres.</summary>
    public required float DepositSpacingBetweenClusters { get; init; }

    /// <summary>The least distance from a Deposit to an HQ centre, in metres.</summary>
    public required float DepositHqClearance { get; init; }

    /// <summary>The least distance from a Deposit to a Cliff, a Ramp or unwalkable ground, in metres.</summary>
    public required float DepositCliffClearance { get; init; }

    /// <summary>The two Clusters of a pair may differ in ground distance to their HQs by this much, in metres (at most the nearest-good tolerance).</summary>
    public required float ClusterPairTolerance { get; init; }

    /// <summary>Cluster Spread: where Spread 0 aims non-starter Clusters, as a share of the way to the contested middle.</summary>
    public required double ClusterSpreadMinTarget { get; init; }

    /// <summary>Cluster Spread: how wide the band around the aimed-at share is (a Gaussian sigma).</summary>
    public required double ClusterSpreadBandWidth { get; init; }

    // ---- Fairness ----

    /// <summary>Fairness: how far the sides' nearest Deposits of each Raw resource may differ, in metres.</summary>
    public required float NearestGoodTolerance { get; init; }

    /// <summary>Fairness: the ground-path radius around each HQ whose buildable area is compared.</summary>
    public required float BuildableAreaRadius { get; init; }

    /// <summary>Fairness: the smaller side's buildable area may fall short of the larger by this fraction.</summary>
    public required float BuildableAreaTolerance { get; init; }

    /// <summary>Fairness: buildable area leaves out cells closer than this to a Cliff, a Ramp or unwalkable ground, in metres.</summary>
    public required float BuildableEdgeClearance { get; init; }

    /// <summary>Fairness: buildable area leaves out cells closer than this to a Deposit, in metres.</summary>
    public required float BuildableDepositClearance { get; init; }

    // ---- Elevation and Ramps ----

    /// <summary>Elevation: the largest Elevation coverage the Map settings may ask for, in percent.</summary>
    public required int MaxElevationCoverage { get; init; }

    /// <summary>Elevation: roughly how wide a raised area or a gap between two is, in metres.</summary>
    public required float ElevationFeatureSize { get; init; }

    /// <summary>Elevation: each level above the first covers about this share of the level below it.</summary>
    public required double UpperLevelShare { get; init; }

    /// <summary>Elevation: plateau edges are opened by this many cells, so no part of a level is thinner than about twice it.</summary>
    public required int PlateauOpeningCells { get; init; }

    /// <summary>Elevation: a flat area smaller than this many cells merges into the ground around it.</summary>
    public required int MinPlateauArea { get; init; }

    /// <summary>Elevation: how much of a level stays around a higher level on it, in metres.</summary>
    public required float TerraceWidth { get; init; }

    /// <summary>Ramps: how many cells a Ramp runs to climb one level (at least 4).</summary>
    public required int RampLength { get; init; }

    /// <summary>Ramps: how many cells wide a Ramp is.</summary>
    public required int RampWidth { get; init; }

    /// <summary>Ramps: flat cells kept clear beyond each end of a Ramp, so it opens onto walkable ground.</summary>
    public required int RampLandingCells { get; init; }

    /// <summary>Ramps: the least gap between two Ramps, in metres.</summary>
    public required float RampSpacing { get; init; }

    /// <summary>Ramps: a raised area gets one Ramp down per this many metres of Cliff edge around it, at least one.</summary>
    public required float CliffEdgePerRamp { get; init; }

    /// <summary>Ramps: the least distance between the centres of one raised area's Ramps down, in metres.</summary>
    public required float RampMinGap { get; init; }

    /// <summary>Buildings can't stand on a Ramp or within this many metres of one.</summary>
    public required float RampBuildClearance { get; init; }

    // ---- Obstacles ----

    /// <summary>How many reachable ground cells add one Obstacle at maximum density.</summary>
    public required int ObstacleCellsPerShape { get; init; }

    /// <summary>The minimum gap in cells between Obstacles or from an Obstacle to a terrain edge.</summary>
    public required int ObstacleClearanceCells { get; init; }

    /// <summary>The Obstacle footprints (X × height × Z, in metres) drawn from.</summary>
    public required ValueList<Vector3> ObstacleShapes { get; init; }

    /// <summary>How sharply a full Obstacle bias gathers Obstacles into the band between the HQs.</summary>
    public required double ObstacleMiddleBandSharpness { get; init; }

    // ---- Places kept free ----

    /// <summary>Two Teams are neighbours unless a third is nearer to both than this share of the way between them, in thousandths.</summary>
    public required int NeighbourPerMille { get; init; }

    /// <summary>By how much a place for some has to be further from anyone else, in thousandths of the way it is for them.</summary>
    public required int NearerPerMille { get; init; }

    /// <summary>How much of the ground closed places and the ways round them take at most, in thousandths.</summary>
    public required int MostClosedPerMille { get; init; }

    /// <summary>How often another set is looked for when one would cut off ground.</summary>
    public required int MostCutOff { get; init; }

    /// <summary>By how much less fair the next try for a place that comes last may be, in thousandths.</summary>
    public required int FairnessStepPerMille { get; init; }

    /// <summary>On how many choices of HQs a try looks for room for closed places before it gives up its hills.</summary>
    public required int ClosedSiteTries { get; init; }

    /// <summary>How many tries a Map gets to have enough closed places, when nothing else is wrong with it.</summary>
    public required int ClosedTries { get; init; }

    /// <summary>How much wider the hills get each time <see cref="ClosedTries"/> tries found no room, in percent.</summary>
    public required int WiderHillsPercent { get; init; }

    /// <summary>How often the hills get wider.</summary>
    public required int MostWiderHills { get; init; }

    /// <summary>How much of the middle is level once the hills got wider, in metres; wide enough for a ground for Map events and the Ramps down to it.</summary>
    public required float OpenMiddleRadius { get; init; }

    /// <summary>With an open middle: how far the furthest HQ is from it, as the share of all sites that are nearer, in thousandths.</summary>
    public required int HqRingAtPerMille { get; init; }

    /// <summary>With an open middle: by how much an HQ may be nearer to it than the furthest, in thousandths.</summary>
    public required int HqRingPerMille { get; init; }

    /// <summary>How far from the middle the room kept there may be, in thousandths of the width of the Map.</summary>
    public required int MiddleRoomPerMille { get; init; }

    /// <summary>
    /// Why these rules can't generate a Map (empty when they can): a zero or reversed value the
    /// stages divide by or draw between, such as rules built by hand without match_rules.tres.
    /// </summary>
    public string Problem()
    {
        if (RetryBudget < 1 || TriesWithFill < 1 || MinMapSide < 1 || MaxMapSide < MinMapSide)
        {
            return "The retry budget and Map size limits must be positive.";
        }

        if (HourglassWaistMin <= 0 || HourglassWaistMax < HourglassWaistMin || IrregularHarmonics < 1
            || IrregularWobbleMax < IrregularWobbleMin || IrregularMinRadius <= 0)
        {
            return "The outline tuning is incomplete.";
        }

        if (HqFootprint.X <= 0f || HqFootprint.Y <= 0f || HqNearlyFarthestShare <= 0f || ElevatedHqDetourCapPercent < 100
            || MinFourSideMapSide < 1 || MinFourSideOutlinedMapSide < 1 || MinAllyHqGroundDistance <= 0f || EnemyHqDistanceTolerance < 0f)
        {
            return "The HQ tuning is incomplete.";
        }

        if (DepositFootprint.X < MapTerrain.CellSize || DepositFootprint.Y < MapTerrain.CellSize || InteractionReach <= 0f
            || StationFootprint.X <= 0f || StationFootprint.Y <= 0f || StationReach <= 0f)
        {
            return "The Deposit footprint must be at least a cell across and the Worker reach positive.";
        }

        if (DepositSpacingInCluster - SimMath.Max(DepositFootprint.X, DepositFootprint.Y) < MapTerrain.AgentRadius * 2f)
        {
            return "Deposits of one Cluster must leave room for a Unit between them.";
        }

        if (ClusterSpacing <= 0f || DepositSpacingInCluster <= 0f || DepositStepMax < DepositStepMin || ClusterSpreadBandWidth <= 0
            || RawResources.Any(resource => resource.ClusterRadius <= 0f))
        {
            return "The Cluster tuning is incomplete.";
        }

        if (RampLength < 4 || RampWidth < 1 || RampLandingCells < 1 || CliffEdgePerRamp <= 0f || RampMinGap < 0f || ElevationFeatureSize <= 0f || UpperLevelShare <= 0)
        {
            return "The Elevation and Ramp tuning is incomplete.";
        }

        if (ObstacleShapes.Count == 0 || ObstacleCellsPerShape < 1)
        {
            return "The Obstacle tuning is incomplete.";
        }

        if (RawResources.Any(resource => resource.Deposits.Max < 1))
        {
            return "Every Cluster needs at least one Deposit.";
        }

        if (RawResources.Select(resource => resource.Good).Distinct().Count() != RawResources.Count)
        {
            return "A Raw resource is listed more than once.";
        }

        if (Reserved.Count > 0 && (FairnessStepPerMille < 1 || ClosedSiteTries < 1 || ClosedTries < 1 || NearerPerMille < 1000 || NeighbourPerMille < 1 || HqRingAtPerMille is < 1 or > 1000))
        {
            return "The tuning of the places to keep free is incomplete.";
        }

        if (Reserved.Any(places => !places.IsSound) || ClosedRamp is { IsSound: false })
        {
            return "The places to keep free have a number that makes no sense.";
        }

        if (TimedLand is { Land.IsSound: false })
        {
            return "The layout of ground that closes has a number that makes no sense.";
        }

        if (Fill != null && !FillLayout.IsSound)
        {
            return "The tuning of what covers a Map is incomplete.";
        }

        return string.Empty;
    }

    /// <summary>
    /// Why <paramref name="settings"/> make a Map too small for <see cref="Format"/>'s HQs (empty
    /// when they fit): Match setup shows it for a Map preset it disables, and the generator fails with it.
    /// </summary>
    public string SizeProblem(MapSettings settings)
    {
        ArgumentNullException.ThrowIfNull(settings);
        if (HqCount < 4)
        {
            return string.Empty;
        }

        int least = MinFourSideMapSideFor(settings.Shape);
        if (SimMath.Min(settings.Width, settings.EffectiveDepth) >= least)
        {
            return string.Empty;
        }

        return $"Too small for four HQs: a {settings.Shape} Map needs Width and Depth of at least {least} m.";
    }

    /// <summary>How big a Map of these <paramref name="settings"/> really gets with this <see cref="Format"/>: what is chosen is its size for two Sides (<see cref="GroundPerMoreSidePercent"/>), and none gets bigger than <see cref="MaxMapSide"/>.</summary>
    public MapSettings Grown(MapSettings settings)
    {
        ArgumentNullException.ThrowIfNull(settings);
        int more = GroundPerMoreSidePercent * SimMath.Max(0, HqCount - 2);
        if (more == 0)
        {
            return settings;
        }

        float longer = SimMath.Sqrt(1f + (more / 100f));
        return settings with { Width = Longer(settings.Width), Depth = Longer(settings.Depth) };

        // An even number of cells, so that the middle lies as it does on every ready-made Map.
        int Longer(int side) => SimMath.Max(side, SimMath.Min(MaxMapSide, (int)SimMath.Round(side * longer / 2f) * 2));
    }

    /// <summary>The least Width and Depth, in metres, of a <paramref name="shape"/> Map for four Sides.</summary>
    public int MinFourSideMapSideFor(MapShape shape) =>
        shape is MapShape.Hourglass or MapShape.Irregular ? MinFourSideOutlinedMapSide : MinFourSideMapSide;
}
