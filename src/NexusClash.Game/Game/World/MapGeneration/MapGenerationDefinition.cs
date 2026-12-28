using System;
using System.Linq;
using Godot;
using NexusClash.Simulation.MapGeneration;

namespace NexusClash.World.MapGeneration;

/// <summary>
/// Editor-authored Map generator tuning in match_rules.tres: Map size limits, outline shapes, HQ
/// placement, Cluster and Deposit spacing, Elevation and Ramp shapes, Obstacles, fairness
/// tolerances and the retry budget. match_rules.tres is the one authority for these values, so
/// none has a default here; <see cref="ToRules"/> snapshots them for the generator.
/// </summary>
[GlobalClass]
public sealed partial class MapGenerationDefinition : Resource
{
    [Export] public int RetryBudget { get; set; }
    [Export] public int TriesWithFill { get; set; }
    [Export] public int MinMapSide { get; set; }
    [Export] public int MaxMapSide { get; set; }
    [Export] public double HourglassWaistMin { get; set; }
    [Export] public double HourglassWaistMax { get; set; }
    [Export] public int IrregularHarmonics { get; set; }
    [Export] public double IrregularWobbleMin { get; set; }
    [Export] public double IrregularWobbleMax { get; set; }
    [Export] public double IrregularMinRadius { get; set; }
    [Export] public float HqEdgeInset { get; set; }
    [Export] public float MinHqGroundDistance { get; set; }
    [Export] public float HqNearlyFarthestShare { get; set; }
    [Export] public int ElevatedHqDetourCapPercent { get; set; }
    [Export] public float RoomyHqSiteShare { get; set; }
    [Export] public float HqFlatClearance { get; set; }
    [Export] public float MinAllyHqGroundDistance { get; set; }
    [Export] public int MinFourSideMapSide { get; set; }
    [Export] public int MinFourSideOutlinedMapSide { get; set; }
    [Export] public float EnemyHqDistanceTolerance { get; set; }
    [Export] public float StarterClusterMinDistance { get; set; }
    [Export] public float StarterClusterMaxDistance { get; set; }
    [Export] public float ClusterSpacing { get; set; }
    [Export] public float ClusterHqClearance { get; set; }
    [Export] public float ClusterEdgeInset { get; set; }
    [Export] public float DepositSpacingInCluster { get; set; }
    [Export] public Vector2 DepositFootprint { get; set; }
    [Export] public float DepositStepMin { get; set; }
    [Export] public float DepositStepMax { get; set; }
    [Export] public float DepositSpacingBetweenClusters { get; set; }
    [Export] public float DepositHqClearance { get; set; }
    [Export] public float DepositCliffClearance { get; set; }
    [Export] public float ClusterPairTolerance { get; set; }
    [Export] public double ClusterSpreadMinTarget { get; set; }
    [Export] public double ClusterSpreadBandWidth { get; set; }
    [Export] public float NearestGoodTolerance { get; set; }
    [Export] public float BuildableAreaRadius { get; set; }
    [Export] public float BuildableAreaTolerance { get; set; }
    [Export] public float BuildableEdgeClearance { get; set; }
    [Export] public float BuildableDepositClearance { get; set; }
    [Export] public int MaxElevationCoverage { get; set; }
    [Export] public float ElevationFeatureSize { get; set; }
    [Export] public double UpperLevelShare { get; set; }
    [Export] public int PlateauOpeningCells { get; set; }
    [Export] public int MinPlateauArea { get; set; }
    [Export] public float TerraceWidth { get; set; }
    [Export] public int RampLength { get; set; }
    [Export] public int RampWidth { get; set; }
    [Export] public int RampLandingCells { get; set; }
    [Export] public float RampSpacing { get; set; }
    [Export] public float CliffEdgePerRamp { get; set; }
    [Export] public float RampMinGap { get; set; }
    [Export] public float RampBuildClearance { get; set; }
    [Export] public int ObstacleCellsPerShape { get; set; }
    [Export] public int ObstacleClearanceCells { get; set; }
    [Export] public double ObstacleMiddleBandSharpness { get; set; }
    [Export] public int NeighbourPerMille { get; set; }
    [Export] public int NearerPerMille { get; set; }
    [Export] public int MostClosedPerMille { get; set; }
    [Export] public int MostCutOff { get; set; }
    [Export] public int FairnessStepPerMille { get; set; }
    [Export] public int ClosedSiteTries { get; set; }
    [Export] public int ClosedTries { get; set; }
    [Export] public int WiderHillsPercent { get; set; }
    [Export] public int MostWiderHills { get; set; }
    [Export] public float OpenMiddleRadius { get; set; }
    [Export] public int HqRingAtPerMille { get; set; }
    [Export] public int HqRingPerMille { get; set; }
    [Export] public int MiddleRoomPerMille { get; set; }

    /// <summary>How the fill of a world is laid between everything else.</summary>
    [Export] public FillLayoutDefinition? FillLayout { get; set; }

    /// <summary>The Obstacle footprints (X × height × Z, in metres) the generator draws from.</summary>
    [Export] public Vector3[] ObstacleShapes { get; set; } = [];

    /// <summary>
    /// A plain snapshot for the generator. The HQ and Resource Station measures come from the
    /// catalogs and match rules, and the Raw resources and Elevation limit from the Environment, not from here; <see cref="MapGenerationRulesConfig"/> fills them in.
    /// </summary>
    public MapGenerationRules ToRules()
    {
        return new MapGenerationRules
        {
            RetryBudget = RetryBudget,
            TriesWithFill = TriesWithFill,
            MinMapSide = MinMapSide,
            MaxMapSide = MaxMapSide,
            HourglassWaistMin = HourglassWaistMin,
            HourglassWaistMax = HourglassWaistMax,
            IrregularHarmonics = IrregularHarmonics,
            IrregularWobbleMin = IrregularWobbleMin,
            IrregularWobbleMax = IrregularWobbleMax,
            IrregularMinRadius = IrregularMinRadius,
            HqEdgeInset = HqEdgeInset,
            MinHqGroundDistance = MinHqGroundDistance,
            HqNearlyFarthestShare = HqNearlyFarthestShare,
            ElevatedHqDetourCapPercent = ElevatedHqDetourCapPercent,
            RoomyHqSiteShare = RoomyHqSiteShare,
            HqFlatClearance = HqFlatClearance,
            MinAllyHqGroundDistance = MinAllyHqGroundDistance,
            MinFourSideMapSide = MinFourSideMapSide,
            MinFourSideOutlinedMapSide = MinFourSideOutlinedMapSide,
            EnemyHqDistanceTolerance = EnemyHqDistanceTolerance,
            StarterClusterMinDistance = StarterClusterMinDistance,
            StarterClusterMaxDistance = StarterClusterMaxDistance,
            ClusterSpacing = ClusterSpacing,
            ClusterHqClearance = ClusterHqClearance,
            ClusterEdgeInset = ClusterEdgeInset,
            DepositSpacingInCluster = DepositSpacingInCluster,
            DepositFootprint = DepositFootprint.ToNumerics(),
            DepositStepMin = DepositStepMin,
            DepositStepMax = DepositStepMax,
            DepositSpacingBetweenClusters = DepositSpacingBetweenClusters,
            DepositHqClearance = DepositHqClearance,
            DepositCliffClearance = DepositCliffClearance,
            ClusterPairTolerance = ClusterPairTolerance,
            ClusterSpreadMinTarget = ClusterSpreadMinTarget,
            ClusterSpreadBandWidth = ClusterSpreadBandWidth,
            NearestGoodTolerance = NearestGoodTolerance,
            BuildableAreaRadius = BuildableAreaRadius,
            BuildableAreaTolerance = BuildableAreaTolerance,
            BuildableEdgeClearance = BuildableEdgeClearance,
            BuildableDepositClearance = BuildableDepositClearance,
            MaxElevationCoverage = MaxElevationCoverage,
            ElevationFeatureSize = ElevationFeatureSize,
            UpperLevelShare = UpperLevelShare,
            PlateauOpeningCells = PlateauOpeningCells,
            MinPlateauArea = MinPlateauArea,
            TerraceWidth = TerraceWidth,
            RampLength = RampLength,
            RampWidth = RampWidth,
            RampLandingCells = RampLandingCells,
            RampSpacing = RampSpacing,
            CliffEdgePerRamp = CliffEdgePerRamp,
            RampMinGap = RampMinGap,
            RampBuildClearance = RampBuildClearance,
            ObstacleCellsPerShape = ObstacleCellsPerShape,
            ObstacleClearanceCells = ObstacleClearanceCells,
            ObstacleMiddleBandSharpness = ObstacleMiddleBandSharpness,
            NeighbourPerMille = NeighbourPerMille,
            NearerPerMille = NearerPerMille,
            MostClosedPerMille = MostClosedPerMille,
            MostCutOff = MostCutOff,
            FairnessStepPerMille = FairnessStepPerMille,
            ClosedSiteTries = ClosedSiteTries,
            ClosedTries = ClosedTries,
            WiderHillsPercent = WiderHillsPercent,
            MostWiderHills = MostWiderHills,
            OpenMiddleRadius = OpenMiddleRadius,
            HqRingAtPerMille = HqRingAtPerMille,
            HqRingPerMille = HqRingPerMille,
            MiddleRoomPerMille = MiddleRoomPerMille,
            FillLayout = (FillLayout ?? new FillLayoutDefinition()).ToRecord(),
            ObstacleShapes = [.. ObstacleShapes.Select(shape => shape.ToNumerics())],
            HqFootprint = System.Numerics.Vector2.Zero,
            InteractionReach = 0f,
            StationFootprint = System.Numerics.Vector2.Zero,
            StationReach = 0f,
            RawResources = [],
        };
    }
}
