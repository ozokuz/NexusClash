using System.Numerics;
using NexusClash.Simulation.MapGeneration;

namespace NexusClash.Simulation.Tests.Shared;

/// <summary>
/// The Map generator rules the game ships (<see cref="ShippedData"/>): match_rules.tres's Map generator tuning with
/// the footprints and reaches the catalogs and match rules add to it.
/// </summary>
internal static class TestMapRules
{
    /// <summary>The shipped rules for a 1v1 match.</summary>
    public static MapGenerationRules Shipped() => ShippedData.Rules.MapRules;

    /// <summary>Rules with every value zero or empty: what a caller without the authored tuning would have.</summary>
    public static MapGenerationRules Blank() => new()
    {
        RetryBudget = 0,
        MinMapSide = 0,
        MaxMapSide = 0,
        HourglassWaistMin = 0,
        HourglassWaistMax = 0,
        IrregularHarmonics = 0,
        IrregularWobbleMin = 0,
        IrregularWobbleMax = 0,
        IrregularMinRadius = 0,
        HqEdgeInset = 0f,
        MinHqGroundDistance = 0f,
        HqNearlyFarthestShare = 0f,
        ElevatedHqDetourCapPercent = 0,
        RoomyHqSiteShare = 0f,
        HqFlatClearance = 0f,
        MinAllyHqGroundDistance = 0f,
        MinFourSideMapSide = 0,
        MinFourSideOutlinedMapSide = 0,
        EnemyHqDistanceTolerance = 0f,
        StarterClusterMinDistance = 0f,
        StarterClusterMaxDistance = 0f,
        ClusterSpacing = 0f,
        ClusterHqClearance = 0f,
        ClusterEdgeInset = 0f,
        RawResources = [],
        DepositSpacingInCluster = 0f,
        DepositFootprint = Vector2.Zero,
        DepositStepMin = 0f,
        DepositStepMax = 0f,
        DepositSpacingBetweenClusters = 0f,
        DepositHqClearance = 0f,
        DepositCliffClearance = 0f,
        ClusterPairTolerance = 0f,
        ClusterSpreadMinTarget = 0,
        ClusterSpreadBandWidth = 0,
        NearestGoodTolerance = 0f,
        BuildableAreaRadius = 0f,
        BuildableAreaTolerance = 0f,
        BuildableEdgeClearance = 0f,
        BuildableDepositClearance = 0f,
        MaxElevationCoverage = 0,
        ElevationFeatureSize = 0f,
        UpperLevelShare = 0,
        PlateauOpeningCells = 0,
        MinPlateauArea = 0,
        TerraceWidth = 0f,
        RampLength = 0,
        RampWidth = 0,
        RampLandingCells = 0,
        RampSpacing = 0f,
        CliffEdgePerRamp = 0f,
        RampMinGap = 0f,
        RampBuildClearance = 0f,
        ObstacleCellsPerShape = 0,
        ObstacleClearanceCells = 0,
        ObstacleShapes = [],
        ObstacleMiddleBandSharpness = 0,
        NeighbourPerMille = 0,
        NearerPerMille = 0,
        MostClosedPerMille = 0,
        MostCutOff = 0,
        FairnessStepPerMille = 0,
        ClosedSiteTries = 0,
        ClosedTries = 0,
        WiderHillsPercent = 0,
        MostWiderHills = 0,
        OpenMiddleRadius = 0f,
        HqRingAtPerMille = 0,
        HqRingPerMille = 0,
        MiddleRoomPerMille = 0,
        HqFootprint = Vector2.Zero,
        InteractionReach = 0f,
        StationFootprint = Vector2.Zero,
        StationReach = 0f
    };
}
