using NexusClash.Match;
using NexusClash.Simulation.Definitions;

namespace NexusClash.Tests.Data;

/// <summary>The Bot tuning record the authored values must convert to, copied by hand field by field.</summary>
internal static class ExpectedBotTuning
{
    public static BotTuningRecord RecordOf(BotTuningValues v) => new()
    {
        ReserveCount = v.ReserveCount,
        AttackLaunchCount = v.AttackLaunchCount,
        FallbackLaunchCount = v.FallbackLaunchCount,
        FallbackWaitSeconds = v.FallbackWaitSeconds,
        DecisionInterval = v.DecisionInterval,
        HqDefenseRadius = v.HqDefenseRadius,
        LocalThreatRadius = v.LocalThreatRadius,
        RouteTargetRadius = v.RouteTargetRadius,
        ThreatClearGraceSeconds = v.ThreatClearGraceSeconds,
        RallyDistanceFromHq = v.RallyDistanceFromHq,
        RallyArrivalTolerance = v.RallyArrivalTolerance,
        RegroupRadius = v.RegroupRadius,
        PreferredBuildingSeparation = v.PreferredBuildingSeparation,
        PlacementThreatRadius = v.PlacementThreatRadius,
        MaxBuildDetourFactor = v.MaxBuildDetourFactor,
        MinDonorStationWorkers = v.MinDonorStationWorkers,
        OpeningDesiredWorkersMin = v.OpeningDesiredWorkersMin,
        PostOpeningDesiredWorkersMin = v.PostOpeningDesiredWorkersMin,
        MaxDesiredWorkers = v.MaxDesiredWorkers,
        WaveRetargetDistance = v.WaveRetargetDistance,
        SecondHqMinWorkers = v.SecondHqMinWorkers,
        SecondHqMinDistance = v.SecondHqMinDistance,
        SecondHqRingCount = v.SecondHqRingCount,
        SecondHqRingStep = v.SecondHqRingStep,
        WaveStoppingDistance = v.WaveStoppingDistance,
        HeroRetreatHpShare = v.HeroRetreatHpShare,
        HeroReviveStockFactor = v.HeroReviveStockFactor,
        HeroEngageRadius = v.HeroEngageRadius,
        HeroLeashRadius = v.HeroLeashRadius,
        HeroClusterSize = v.HeroClusterSize,
        HeroHealedHpShare = v.HeroHealedHpShare,
        HeroFollowStoppingDistance = v.HeroFollowStoppingDistance,
        HeroUnderFireSeconds = v.HeroUnderFireSeconds,
        HeroUnitsToSpeedUp = v.HeroUnitsToSpeedUp,
        HeroUnitsToHelp = v.HeroUnitsToHelp,
        HeroEnemiesOnALine = v.HeroEnemiesOnALine,
        HeroLineStockFactor = v.HeroLineStockFactor,
        HeroHurtBuildingShare = v.HeroHurtBuildingShare,
        HeroSiteWorkLeft = v.HeroSiteWorkLeft,
        HeroBuildingsToCrank = v.HeroBuildingsToCrank,
        HeroTravelMaxSeconds = v.HeroTravelMaxSeconds,
        HeroTravellerRadius = v.HeroTravellerRadius,
        PileWorkers = v.PileWorkers,
        PileMaxDistance = v.PileMaxDistance,
        CrankStartHpShare = v.CrankStartHpShare,
        CrankStopHpShare = v.CrankStopHpShare,
        FightersPerHelper = v.FightersPerHelper,
        OathMinChance = v.OathMinChance,
        OathChangeLag = v.OathChangeLag,
        OathWorkersMin = v.OathWorkersMin,
        OathBuildingsMax = v.OathBuildingsMax,
        OathGroundShare = v.OathGroundShare,
    };
}
