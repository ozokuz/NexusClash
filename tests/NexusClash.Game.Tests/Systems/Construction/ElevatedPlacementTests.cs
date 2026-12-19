using System.Collections.Generic;
using System.Threading.Tasks;
using GdUnit4;
using Godot;
using NexusClash.Data;
using NexusClash.Entities.Robots;
using NexusClash.Match;
using NexusClash.Simulation;
using NexusClash.Simulation.MapGeneration;
using NexusClash.Systems.Construction;
using NexusClash.Tests.Shared;
using NexusClash.World;
using static GdUnit4.Assertions;

namespace NexusClash.Tests.Systems.Construction;

/// <summary>
/// Building placement on a stepped Map: Buildings stand on their level's ground, are refused on
/// and next to Ramps, and can't straddle a Cliff. Uses <see cref="ElevationTestMaps.TwoLevelMap"/>.
/// </summary>
[TestSuite]
public sealed class ElevatedPlacementTests
{
    [TestCase]
    [RequireGodotRuntime]
    public async Task BuildingsStandOnTheirLevelAndKeepClearOfRampsAndCliffs()
    {
        ISceneRunner runner = ISceneRunner.Load(new Node3D { Name = "ElevatedPlacementScene" });
        Node3D root = new() { Name = "ElevatedPlacementRoot" };
        runner.Scene().AddChild(root);

        try
        {
            ArenaBuildResult arena = await NavTestHelper.BuildArenaAndSyncAsync(
                runner, root, MatchConfig.LoadDefault(), ElevationTestMaps.TwoLevelMap(withRamp: true));
            MatchController match = arena.MatchController;
            match.InitializeMatch();
            await runner.SimulateFrames(1);
            // Placement needs current sight: post two Player Robots by the spots under test.
            IReadOnlyList<Robot> robots = match.GetRobots(SideId.Cyan);
            robots[0].GlobalPosition = new Vector3(-3f, 0f, 6f);
            robots[1].GlobalPosition = new Vector3(14f, MapTerrain.LevelHeight, 5f);
            match.GetSide(SideId.Cyan).Stockpile.Add(GoodType.Wood, 500);
            match.GetSide(SideId.Cyan).Stockpile.Add(GoodType.Ore, 500);

            // High ground: valid, and the Building stands on the level's ground.
            PlacementValidationResult high = Validate(match, new Vector3(14f, 0f, 12f));
            AssertThat(high.Reason).IsEqual(PlacementFailureReason.None);
            AssertThat(high.PlacementPosition.Y).IsEqual(MapTerrain.LevelHeight);

            // On the Ramp, and with the footprint 0.65 m from the Ramp's low end.
            AssertThat(Validate(match, new Vector3(-2f, 0f, 0.5f)).Reason).IsEqual(PlacementFailureReason.NearRamp);
            AssertThat(Validate(match, new Vector3(-5.9f, 0f, 0.5f)).Reason).IsEqual(PlacementFailureReason.NearRamp);

            // Clear of the Ramp's 1 m margin on low ground.
            AssertThat(Validate(match, new Vector3(-6.5f, 0f, 10f)).Reason).IsEqual(PlacementFailureReason.None);

            // Straddling the Cliff between the levels.
            AssertThat(Validate(match, new Vector3(0f, 0f, 15f)).Reason).IsEqual(PlacementFailureReason.UnbuildableGround);
        }
        finally
        {
            NavTestHelper.DisposeArenaRoot(root);
        }
    }

    private static PlacementValidationResult Validate(MatchController match, Vector3 position) =>
        BuildingPlacementService.ValidatePlacement(SideId.Cyan, BuildingType.Turret, position, match);
}
