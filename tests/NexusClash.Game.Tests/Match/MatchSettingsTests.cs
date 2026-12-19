using GdUnit4;
using NexusClash.Match;
using NexusClash.Simulation;
using NexusClash.Simulation.MapGeneration;
using NexusClash.Simulation.Goods;
using NexusClash.Systems.Goods;
using NexusClash.Tests.Shared;
using static GdUnit4.Assertions;

namespace NexusClash.Tests.Match;

/// <summary>
/// Seam tests for the pure <see cref="MatchSettings"/> value: each option level produces the
/// specified <see cref="MatchConfig"/> values when applied to a config built from the match rules.
/// </summary>
[TestSuite]
[RequireGodotRuntime]
public sealed class MatchSettingsTests
{
    private static MatchConfig Apply(MatchSettings settings)
    {
        MatchRulesResource rules = MatchConfig.LoadDefaultRules();
        var config = MatchConfig.FromRules(rules);
        settings.ApplyTo(config, rules);
        return config;
    }

    [TestCase]
    public void StartingResourcesScaleEveryGoodRoundingDownAndKeepFourWorkers()
    {
        MatchConfig meager = Apply(MatchSettings.Default with { StartingResources = StartingResourcesLevel.Meager });
        AssertThat(meager.StartingStockpile).IsEqual(new GoodAmounts(wood: 20, ore: 10, crystal: 4, metal: 0, ammo: 12));
        AssertThat(meager.StartingWorkers).IsEqual(4);

        MatchConfig standard = Apply(MatchSettings.Default with { StartingResources = StartingResourcesLevel.Standard });
        AssertThat(standard.StartingStockpile).IsEqual(new GoodAmounts(wood: 40, ore: 20, crystal: 8, metal: 0, ammo: 24));
        AssertThat(standard.StartingWorkers).IsEqual(4);

        MatchConfig plentiful = Apply(MatchSettings.Default with { StartingResources = StartingResourcesLevel.Plentiful });
        AssertThat(plentiful.StartingStockpile).IsEqual(new GoodAmounts(wood: 80, ore: 40, crystal: 16, metal: 0, ammo: 48));
        AssertThat(plentiful.StartingWorkers).IsEqual(4);
    }

    [TestCase]
    public void MeagerStartingResourcesRoundOddAmountsDown()
    {
        var rules = (MatchRulesResource)MatchConfig.LoadDefaultRules().Duplicate();
        rules.StartingWood = 41;
        rules.StartingOre = 21;
        rules.StartingCrystal = 7;
        rules.StartingMetal = 3;
        rules.StartingAmmo = 25;
        var config = MatchConfig.FromRules(rules);

        (MatchSettings.Default with { StartingResources = StartingResourcesLevel.Meager }).ApplyTo(config, rules);

        AssertThat(config.StartingStockpile).IsEqual(new GoodAmounts(wood: 20, ore: 10, crystal: 3, metal: 1, ammo: 12));
    }

    [TestCase]
    public void DepositYieldMultipliesEachGoodsDepositYieldRoundingDown()
    {
        MatchConfig poor = Apply(MatchSettings.Default with { DepositYield = DepositYieldLevel.Poor });
        AssertThat(poor.GetDepositYield(RawResourceType.Wood)).IsEqual(120);
        AssertThat(poor.GetDepositYield(RawResourceType.Ore)).IsEqual(120);
        AssertThat(poor.GetDepositYield(RawResourceType.Crystal)).IsEqual(45);

        MatchConfig standard = Apply(MatchSettings.Default with { DepositYield = DepositYieldLevel.Standard });
        AssertThat(standard.GetDepositYield(RawResourceType.Wood)).IsEqual(200);
        AssertThat(standard.GetDepositYield(RawResourceType.Ore)).IsEqual(200);
        AssertThat(standard.GetDepositYield(RawResourceType.Crystal)).IsEqual(75);

        MatchConfig rich = Apply(MatchSettings.Default with { DepositYield = DepositYieldLevel.Rich });
        AssertThat(rich.GetDepositYield(RawResourceType.Wood)).IsEqual(300);
        AssertThat(rich.GetDepositYield(RawResourceType.Ore)).IsEqual(300);
        AssertThat(rich.GetDepositYield(RawResourceType.Crystal)).IsEqual(112);
    }

    [TestCase]
    public void MapSettingsFlowThroughApplyToConfig()
    {
        MapSettings customMap = TestMapSettings.Standard(MapShape.Round, 112, 112)
        with
        {
            WoodClusters = 10,
            OreClusters = 8,
            CrystalClusters = 4,
            StarterClustersPerSide = 1,
            ClusterSpread = 0.8f,
            CrystalPrefersHighGround = true,
            ElevationLevels = 3,
            ElevationCoverage = 25
        };
        MatchConfig config = Apply(MatchSettings.Default with { Map = customMap, MapSeed = 99 });

        AssertThat(config.MapSettings).IsEqual(customMap);
        AssertThat(config.MapSeed).IsEqual(99);
    }

    [TestCase]
    public void DefaultsAreTheHostAgainstABotWithMiddleLevelsAndDefaultMap()
    {
        MatchSettings defaults = MatchSettings.Default;
        AssertThat(defaults.Seats).IsEqual(MatchSeats.HostVsBot);
        AssertThat(defaults.StartingResources).IsEqual(StartingResourcesLevel.Standard);
        AssertThat(defaults.DepositYield).IsEqual(DepositYieldLevel.Standard);
        AssertThat(defaults.Map).IsEqual(MatchSettings.Default.Map);
    }
}
