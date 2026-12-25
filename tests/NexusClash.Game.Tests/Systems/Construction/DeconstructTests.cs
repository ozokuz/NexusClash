using System.Threading.Tasks;
using GdUnit4;
using Godot;
using NexusClash.Data;
using NexusClash.Entities.Buildings;
using NexusClash.Match;
using NexusClash.Simulation;
using NexusClash.Tools;
using NexusClash.Systems.Construction;
using NexusClash.Tests.Shared;
using NexusClash.World;
using static GdUnit4.Assertions;

namespace NexusClash.Tests.Systems.Construction;

/// <summary>
/// The Deconstruct and Demolish buttons' service: it names why an order is refused and sends an
/// accepted one to the match, which applies it on the next tick. The removal rules themselves are
/// simulation tests (DestructionTests, BuildingOrderTests).
/// </summary>
[TestSuite]
public sealed class DeconstructTests
{
    [TestCase]
    [RequireGodotRuntime]
    public async Task RefusalsNameTheirReasonAndAnAcceptedDeconstructReachesTheMatch()
    {
        ISceneRunner runner = ISceneRunner.Load(new Node3D { Name = "DeconstructTestScene" });
        var root = (Node3D)runner.Scene();
        ArenaBuildResult arena = await NavTestHelper.BuildArenaAndSyncAsync(runner, root);
        try
        {
            MatchController match = arena.MatchController;
            match.InitializeMatch();
            Building hq = match.PlayerHq!;
            Vector3 pos = OpenGround.Near(match, hq.GlobalPosition + new Vector3(12f, 0f, 0f), 8f);
            Building factory = ArenaBuilder.CreateBuildingNode(
                "FactoryUnderTest", pos, SideId.Cyan, BuildingIds.MetalFactory, arena.Config, (Node?)match.BuildingsContainer ?? match, startUnderConstruction: false);
            match.RegisterBuilding(factory);

            AssertThat(BuildingRemovalService.TryDemolish(hq, match, out string demolishReason)).IsFalse();
            AssertThat(demolishReason).IsEqual(BuildingRemovalService.CannotDemolishHqReason);
            AssertThat(BuildingRemovalService.TryDeconstruct(hq, match, out string deconstructReason)).IsFalse();
            AssertThat(deconstructReason).IsEqual(BuildingRemovalService.HqNeedsAnotherHqReason);

            MatchStaging.Damage(factory, 10);
            AssertThat(BuildingRemovalService.TryDeconstruct(factory, match, out string underAttack)).IsFalse();
            AssertThat(underAttack).Contains("Under attack");

            match.RunTicks(Mathf.CeilToInt(5.1f * TickRate.TicksPerSecond));
            AssertThat(BuildingRemovalService.TryDeconstruct(factory, match, out string accepted)).IsTrue();
            AssertThat(accepted).IsEmpty();
            AssertThat(factory.IsDeconstructing).IsFalse();
            match.RunTicks(1);
            AssertThat(factory.IsDeconstructing).IsTrue();
        }
        finally
        {
            NavTestHelper.DisposeArenaRoot(root);
        }
    }
}
