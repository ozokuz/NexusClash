using System.Threading.Tasks;
using GdUnit4;
using Godot;
using NexusClash.Data;
using NexusClash.Match;
using NexusClash.Simulation.Definitions;
using NexusClash.Tests.Shared;
using NexusClash.World;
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
        MatchDefinitions? definitions = match.Definitions;
        AssertThat(definitions).IsNotNull();
        AssertThat(definitions!.Rules).IsEqual(config.BuildDefinitions().Rules);
        AssertThat(definitions.Rules.StartingWorkers).IsEqual(config.StartingWorkers);
        AssertThat(definitions.GetRobot(DefinitionIds.Of(RobotType.Worker)).MaxHp).IsEqual(config.WorkerMaxHp);
        AssertThat(definitions.GetBuilding(BuildingIds.Hq).MaxHp).IsEqual(config.Buildings.Hq.MaxHp);
    }
}
