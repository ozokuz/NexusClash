using System.Numerics;
using NexusClash.Simulation.Buildings;
using NexusClash.Simulation.MapGeneration;
using NexusClash.Simulation.Matches;
using NexusClash.Simulation.Navigation;
using NexusClash.Simulation.Tests.Shared;
using Xunit;

namespace NexusClash.Simulation.Tests.Buildings;

/// <summary>
/// Placement on a stepped Map: buildings stand on their level's ground, are refused on and next to
/// Ramps, and can't straddle a Cliff.
/// </summary>
public sealed class ElevatedPlacementTests
{
    [Fact]
    public void BuildingsStandOnTheirLevelAndKeepClearOfRampsAndCliffs()
    {
        GeneratedMap map = TestElevationMaps.TwoLevelMap();
        Match match = new(new MatchStartSettings(MatchFormat.OneVsOne, 1) { Map = map }, ShippedDefinitions.Create(), new DotRecastPathfinder(map.Terrain));
        // Placement needs current sight: two Cyan Workers stand by the spots under test.
        match.SpawnRobot(SideId.Cyan, TestMatches.Worker, new Vector3(-3f, 0f, 6f));
        match.SpawnRobot(SideId.Cyan, TestMatches.Worker, new Vector3(14f, MapTerrain.LevelHeight, 5f));
        TestMatches.RunTicks(match, 1);

        // High ground: valid, and the building stands on the level's ground.
        PlacementCheck high = Check(match, new Vector3(14f, 0f, 12f));
        Assert.Equal(PlacementRejection.None, high.Rejection);
        Assert.Equal(MapTerrain.LevelHeight, high.Position.Y);

        // On the Ramp, and with the footprint 0.65 m from the Ramp's low end.
        Assert.Equal(PlacementRejection.NearRamp, Check(match, new Vector3(-2f, 0f, 0.5f)).Rejection);
        Assert.Equal(PlacementRejection.NearRamp, Check(match, new Vector3(-5.9f, 0f, 0.5f)).Rejection);

        // Clear of the Ramp's 1 m margin on low ground.
        Assert.Equal(PlacementRejection.None, Check(match, new Vector3(-6.5f, 0f, 10f)).Rejection);

        // Straddling the Cliff between the levels.
        Assert.Equal(PlacementRejection.UnbuildableGround, Check(match, new Vector3(0f, 0f, 15f)).Rejection);
    }

    private static PlacementCheck Check(Match match, Vector3 position) => match.CheckPlacement(SideId.Cyan, TestMatches.Turret, position);
}
