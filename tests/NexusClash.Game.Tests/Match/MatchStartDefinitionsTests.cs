using System.Linq;
using System.Threading.Tasks;
using GdUnit4;
using Godot;
using NexusClash.Data;
using NexusClash.Match;
using NexusClash.Simulation;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.MapGeneration;
using NexusClash.Tests.Shared;
using NexusClash.World;
using NexusClash.World.Environments;
using NexusClash.World.MapGeneration;
using static GdUnit4.Assertions;
using NexusClash.Tools;

namespace NexusClash.Tests.Match;

/// <summary>A match converts its Resources into definition records when it starts.</summary>
[TestSuite]
[RequireGodotRuntime]
public sealed class MatchStartDefinitionsTests
{
    private ISceneRunner? _runner;
    private Node3D? _root;

    [AfterTest]
    public void TearDown()
    {
        if (_root != null)
        {
            NavTestHelper.DisposeArenaRoot(_root);
        }

        _root = null;
        _runner = null;
    }

    [TestCase]
    public async Task AStartedMatchHoldsTheRecordsOfItsConfig()
    {
        _runner = ISceneRunner.Load(new Node3D { Name = "DefinitionsScene" });
        _root = new Node3D { Name = "DefinitionsRoot" };
        _runner.Scene().AddChild(_root);
        ArenaBuildResult arena = await NavTestHelper.BuildArenaAndSyncAsync(_runner, _root);
        MatchController match = arena.MatchController;
        match.SetBotEnabled(false);

        match.InitializeMatch();

        MatchConfig config = match.Config!;
        DefinitionId clankers = new("clankers");
        MatchDefinitions? definitions = match.Definitions;
        AssertThat(definitions).IsNotNull();
        AssertThat(definitions!.Rules).IsEqual(config.BuildDefinitions().Rules);
        AssertThat(definitions.Factions.Select(faction => faction.Id)).ContainsExactly(clankers);
        AssertThat(definitions.Factions[0]).IsEqual(config.BuildDefinitions().GetFaction(clankers) with { Needs = [], Mood = null });
        AssertThat(definitions.Goods.Select(good => good.Id)).NotContains(ShippedGoods.Mana);
        AssertThat(definitions.GetUnit(UnitIds.Worker).MaxHp).IsEqual(config.Units.Worker.MaxHp);
        AssertThat(definitions.GetBuilding(BuildingIds.Hq).MaxHp).IsEqual(config.Buildings.Hq.MaxHp);
    }

    /// <summary>The Build bar and the simulation both offer a Match mode's Stations only for Deposits that this Map really has.</summary>
    [TestCase]
    public void AModeOffersItsStationsForTheDepositsOfTheMap()
    {
        DefinitionId coal = new("coal");
        DefinitionId station = new("coal_station");
        var rules = (MatchRulesResource)MatchConfig.LoadDefaultRules().Duplicate();
        var world = (EnvironmentDefinition)rules.EnvironmentCatalog!.Environments[0].Duplicate();
        world.Modes = [];
        world.RawResources = [.. world.RawResources, new RawResourceDefinition { Good = coal.Value, DepositsPerClusterMin = 1, DepositsPerClusterMax = 1, ClusterRadius = 4f }];
        rules.EnvironmentCatalog = new EnvironmentCatalogResource { Environments = [world, .. rules.EnvironmentCatalog.Environments[1..]] }; // Map events name the others.
        var config = MatchConfig.FromRules(rules);
        MapSettings withoutCoal = config.MapSettings;
        config.Mode = new DefinitionId("short_economy");

        AssertThat(config.BuildableBy(SideId.Cyan)).NotContains(station);
        config.MapSettings = withoutCoal.WithClusters(coal, 2);
        AssertThat(config.BuildableBy(SideId.Cyan)).Contains(station);
        AssertThat(config.BuildMatchDefinitions().Factions[0].CanPlace(station)).IsTrue();
        config.Mode = null;
        AssertThat(config.BuildableBy(SideId.Cyan)).NotContains(station);
    }
}
