using System.Linq;
using System.Numerics;
using NexusClash.Simulation.MapGeneration;
using NexusClash.Simulation.Matches;
using NexusClash.Simulation.Navigation;
using NexusClash.Simulation.Tests.Shared;

namespace NexusClash.Simulation.Tests.Matches;

/// <summary>The match cuts every Deposit's footprint out of the navmesh under its entity id, until it is depleted.</summary>
public sealed class DepositNavigationTests
{
    private static readonly Vector3 _from = new(-6f, 0f, 0f);
    private static readonly Vector3 _to = new(6f, 0f, 0f);

    [Fact]
    public void EveryDepositBlocksTheNavmeshUnderItsEntityId()
    {
        Match match = TestMatches.OnGeneratedMap();

        Assert.Equal(
            match.Buildings.Select(b => b.Id.Value).Concat(match.Deposits.Select(d => d.Id.Value)).Order(),
            match.Pathfinder.Obstacles.Keys.Order());
        DepositState deposit = match.Deposits[0];
        Assert.Equal(new NavObstacle(deposit.Position, match.Settings.DepositFootprint), match.Pathfinder.Obstacles[deposit.Id.Value]);
    }

    [Fact]
    public void AnAddedDepositBlocksPathsAtOnce()
    {
        Match match = TestMatches.OnFlatGround();
        float straight = Length(match.Pathfinder.FindPath(_from, _to));

        match.AddDeposit(RawResourceType.Ore, Vector3.Zero, 5);

        Assert.True(Length(match.Pathfinder.FindPath(_from, _to)) > straight + 0.1f);
    }

    [Fact]
    public void ADepletedDepositLeavesTheNavmeshAtTheNextTick()
    {
        Match match = TestMatches.OnFlatGround();
        float straight = Length(match.Pathfinder.FindPath(_from, _to));
        EntityId deposit = match.AddDeposit(RawResourceType.Ore, Vector3.Zero, 1);

        match.ExtractFromDeposit(deposit, 1);
        Assert.True(Length(match.Pathfinder.FindPath(_from, _to)) > straight + 0.1f);
        match.Step();

        Assert.False(match.Pathfinder.Obstacles.ContainsKey(deposit.Value));
        Assert.Equal(straight, Length(match.Pathfinder.FindPath(_from, _to)), 2);
    }

    [Fact]
    public void AKeyframeTakenWhileADepletedDepositWaitsToLeaveTheNavmeshCarriesThatOn()
    {
        Match match = TestMatches.OnFlatGround();
        EntityId deposit = match.AddDeposit(RawResourceType.Ore, Vector3.Zero, 1);
        match.AddDeposit(RawResourceType.Wood, new Vector3(0f, 0f, 8f), 5);
        match.ExtractFromDeposit(deposit, 1);

        SimulationKeyframe keyframe = match.CaptureKeyframe();
        Match twin = new(match.Settings, match.Definitions, new DotRecastPathfinder(MapTerrain.CreateFlat(32, 32)));
        twin.RestoreKeyframe(keyframe);

        Assert.Equal(match.Pathfinder.FindPath(_from, _to).Corners, twin.Pathfinder.FindPath(_from, _to).Corners);
        Assert.Equal(match.Pathfinder.Obstacles.Keys.Order(), twin.Pathfinder.Obstacles.Keys.Order());
        match.Step();
        twin.Step();

        Assert.Equal(match.Pathfinder.FindPath(_from, _to).Corners, twin.Pathfinder.FindPath(_from, _to).Corners);
        Assert.Equal(match.Pathfinder.NavigationVersion, twin.Pathfinder.NavigationVersion);
        Assert.Equal(match.ComputeStateHash(), twin.ComputeStateHash());
    }

    [Fact]
    public void AStagedTerrainObstacleBlocksPathsUntilItIsRemoved()
    {
        Match match = TestMatches.OnFlatGround();
        float straight = Length(match.Pathfinder.FindPath(_from, _to));

        int rock = match.AddTerrainObstacle(new NavObstacle(Vector3.Zero, new Vector2(2f, 2f)));
        Assert.True(Length(match.Pathfinder.FindPath(_from, _to)) > straight + 0.1f);

        match.RemoveTerrainObstacle(rock);
        Assert.Equal(straight, Length(match.Pathfinder.FindPath(_from, _to)), 2);
    }

    private static float Length(NavPath path)
    {
        float length = 0f;
        for (int i = 1; i < path.Corners.Count; i++)
        {
            length += Vector3.Distance(path.Corners[i - 1], path.Corners[i]);
        }

        return length;
    }
}
