using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using NexusClash.Simulation.Buildings;
using NexusClash.Simulation.MapGeneration;
using NexusClash.Simulation.Matches;
using NexusClash.Simulation.Navigation;
using NexusClash.Simulation.Orders;
using NexusClash.Simulation.Tests.Shared;

namespace NexusClash.Simulation.Tests.Buildings;

/// <summary>Buildings, Construction sites and their builders are keyframed and hashed with the rest of the match.</summary>
public sealed class BuildingKeyframeTests
{
    [Fact]
    public void CaptureRestoreAndContinueEqualsAnUninterruptedRun()
    {
        List<ulong> uninterrupted = Run(TestMatches.OnGeneratedMap(), 0, 400);

        Match match = TestMatches.OnGeneratedMap();
        List<ulong> resumed = Run(match, 0, 150);
        SimulationKeyframe keyframe = match.CaptureKeyframe();
        Run(match, 150, 100);
        match.RestoreKeyframe(keyframe);
        resumed.AddRange(Run(match, 150, 250));

        Assert.Equal(uninterrupted, resumed);
    }

    [Fact]
    public void AKeyframeTakenWhileABuildingsDestructionIsPendingCarriesItOut()
    {
        Match match = TestMatches.OnFlatGround();
        EntityId wall = match.AddBuilding(SideId.Cyan, TestMatches.Station, new Vector3(0f, 0f, 0f));
        match.AddBuilding(SideId.Cyan, TestMatches.Hq, new Vector3(-10f, 0f, -10f));
        TestDamage.QueueDestroy(match, wall, from: new Vector3(0f, 0f, 4f));

        SimulationKeyframe keyframe = match.CaptureKeyframe();
        Match twin = new(match.Settings, match.Definitions, new DotRecastPathfinder(MapTerrain.CreateFlat(32, 32)));
        twin.RestoreKeyframe(keyframe);

        // Until the next tick takes it out, the footprint still blocks paths in both.
        NavPath around = match.Pathfinder.FindPath(new Vector3(-6f, 0f, 0f), new Vector3(6f, 0f, 0f));
        Assert.True(around.Corners.Count > 2);
        Assert.Equal(around.Corners, twin.Pathfinder.FindPath(new Vector3(-6f, 0f, 0f), new Vector3(6f, 0f, 0f)).Corners);
        match.Step();
        twin.Step();

        Assert.False(match.TryGetBuilding(wall, out _));
        Assert.Equal(match.Pathfinder.NavigationVersion, twin.Pathfinder.NavigationVersion);
        Assert.Equal(match.ComputeStateHash(), twin.ComputeStateHash());
    }

    [Fact]
    public void RestoringPutsTheFootprintsBackIntoThePathfinder()
    {
        Match match = TestMatches.OnGeneratedMap();
        SimulationKeyframe keyframe = match.CaptureKeyframe();
        EntityId placed = PlaceNearHq(match, SideId.Cyan, 1);
        TestDamage.Destroy(match, match.StartingHqOf(SideId.Orange));

        match.RestoreKeyframe(keyframe);

        Assert.False(match.TryGetBuilding(placed, out _));
        Assert.False(match.Pathfinder.Obstacles.ContainsKey(placed));
        Assert.Equal(
            match.Buildings.Select(b => b.Id).Concat(match.Deposits.Where(d => !d.IsDepleted).Select(d => d.Id)).Order(),
            match.Pathfinder.Obstacles.Keys.Order());
    }

    /// <summary>
    /// Places a Wood Station near each HQ on a schedule with a Worker sent to build it, has Strikers
    /// damage the newest building, and hashes after each tick.
    /// </summary>
    private static List<ulong> Run(Match match, int start, int ticks)
    {
        List<ulong> hashes = new();
        for (int i = start; i < start + ticks; i++)
        {
            if (i % 50 == 10)
            {
                SideId side = (i / 50) % 2 == 0 ? SideId.Cyan : SideId.Orange;
                EntityId site = PlaceNearHq(match, side, i / 50);
                if (!site.IsNone)
                {
                    BuildingState placed = match.GetBuilding(site);
                    EntityId builder = match.SpawnRobot(side, TestMatches.Worker, match.Map!.Terrain.OnGround(placed.Position + new Vector3(2.6f, 0f, 0f)));
                    match.Submit(side, MatchOrder.ForRobots(MatchOrderKind.Build, side, [builder], site));
                }
            }

            if (i % 37 == 0 && match.Buildings.Count > 2)
            {
                TestDamage.QueueDeal(match, match.Buildings[^1].Id, 60);
            }

            match.Step();
            hashes.Add(match.ComputeStateHash());
        }

        return hashes;
    }

    private static EntityId PlaceNearHq(Match match, SideId side, int ring)
    {
        Vector3 hq = match.GetBuilding(match.StartingHqOf(side)).Position;
        for (int attempt = 0; attempt < 64; attempt++)
        {
            float angle = attempt * 0.7f + ring;
            float distance = 6f + (attempt % 8);
            Vector3 at = hq + new Vector3(System.MathF.Cos(angle) * distance, 0f, System.MathF.Sin(angle) * distance);
            OrderOutcome outcome = TestMatches.Place(match, side, TestMatches.Station, at, (uint)attempt);
            if (outcome.Succeeded)
            {
                return outcome.Created;
            }
        }

        return EntityId.None;
    }
}
