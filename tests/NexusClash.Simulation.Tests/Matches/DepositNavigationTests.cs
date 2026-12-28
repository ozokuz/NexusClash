using System.Linq;
using System.Numerics;
using NexusClash.Simulation.Buildings;
using NexusClash.Simulation.MapGeneration;
using NexusClash.Simulation.Matches;
using NexusClash.Simulation.Navigation;
using NexusClash.Simulation.Orders;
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
            match.Buildings.Select(b => b.Id).Concat(match.Deposits.Select(d => d.Id)).Order(),
            match.Pathfinder.Footprints.Keys.Order());
        DepositState deposit = match.Deposits[0];
        Assert.Equal(new NavFootprint(deposit.Position, match.Settings.ClusterDepositFootprint), match.Pathfinder.Footprints[deposit.Id]);
    }

    [Fact]
    public void AnAddedDepositBlocksPathsAtOnce()
    {
        Match match = TestMatches.OnFlatGround();
        float straight = Length(match.Pathfinder.FindPath(_from, _to));

        match.AddDeposit(ShippedGoods.Ore, Vector3.Zero, 5);

        Assert.True(Length(match.Pathfinder.FindPath(_from, _to)) > straight + 0.1f);
    }

    [Fact]
    public void ADepletedDepositLeavesTheNavmeshAtTheNextTick()
    {
        Match match = TestMatches.OnFlatGround();
        float straight = Length(match.Pathfinder.FindPath(_from, _to));
        EntityId deposit = match.AddDeposit(ShippedGoods.Ore, Vector3.Zero, 1);

        match.ExtractFromDeposit(deposit, 1);
        Assert.True(Length(match.Pathfinder.FindPath(_from, _to)) > straight + 0.1f);
        match.Step();

        Assert.False(match.Pathfinder.Footprints.ContainsKey(deposit));
        Assert.Equal(straight, Length(match.Pathfinder.FindPath(_from, _to)), 2);
    }

    [Fact]
    public void AKeyframeTakenWhileADepletedDepositWaitsToLeaveTheNavmeshCarriesThatOn()
    {
        Match match = TestMatches.OnFlatGround();
        EntityId deposit = match.AddDeposit(ShippedGoods.Ore, Vector3.Zero, 1);
        match.AddDeposit(ShippedGoods.Wood, new Vector3(0f, 0f, 8f), 5);
        match.ExtractFromDeposit(deposit, 1);

        SimulationKeyframe keyframe = match.CaptureKeyframe();
        Match twin = new(match.Settings, match.Definitions, TestMaps.FlatPathfinder(32, 32));
        twin.RestoreKeyframe(keyframe);

        Assert.Equal(match.Pathfinder.FindPath(_from, _to).Corners, twin.Pathfinder.FindPath(_from, _to).Corners);
        Assert.Equal(match.Pathfinder.Footprints.Keys.Order(), twin.Pathfinder.Footprints.Keys.Order());
        match.Step();
        twin.Step();

        Assert.Equal(match.Pathfinder.FindPath(_from, _to).Corners, twin.Pathfinder.FindPath(_from, _to).Corners);
        Assert.Equal(match.Pathfinder.NavigationVersion, twin.Pathfinder.NavigationVersion);
        Assert.Equal(match.ComputeStateHash(), twin.ComputeStateHash());
    }

    /// <summary>
    /// Trees that fall together leave the navmesh eight at a time, those first that fell first. Until its turn each stands in the way of paths,
    /// Units and sites. A match restored in between goes on alike.
    /// </summary>
    [Fact]
    public void OfManyDepositsEmptiedAtOnceEightLeaveInATickAndTheRestBlockUntilTheirTurn()
    {
        Match match = TestMatches.OnFlatGround();
        Vector3[] places = [.. Enumerable.Range(0, 20).Select(i => new Vector3((i % 5 * 6f) - 12f, 0f, (i / 5 * 7f) - 10f))];
        EntityId[] trees = [.. places.Select(place => match.AddDeposit(ShippedGoods.Wood, place, 5))];
        EntityId[] walkers = [.. places.Select(place => match.SpawnUnit(SideId.Cyan, TestMatches.Worker, place + new Vector3(-1.3f, 0f, 0f)))];
        TestMatches.RunTicks(match, TickRate.TicksPerSecond - 2);
        for (int i = 0; i < walkers.Length; i++)
        {
            match.Submit(SideId.Cyan, MatchOrder.GroupMove(MatchOrderKind.Move, SideId.Cyan, [walkers[i]], places[i] + new Vector3(2.5f, 0f, 0f), 1.6f, 0.5f));
        }

        Assert.All(ScenarioKeyframes.Step(match).Outcomes, outcome => Assert.True(outcome.Succeeded));

        // Not in the order of their ids.
        int[] fallen = [.. Enumerable.Range(0, 20).Select(i => i * 7 % 20)];
        foreach (int i in fallen)
        {
            match.ExtractFromDeposit(trees[i], 5);
        }

        foreach (int gone in (int[])[0, 8, 16, 20])
        {
            if (gone > 0)
            {
                // From the second of these steps on a copy from a Keyframe runs beside it.
                ScenarioKeyframes.Step(match);
            }

            for (int n = 0; n < fallen.Length; n++)
            {
                Vector3 place = places[fallen[n]];
                Vector3 beside = new(0f, 0f, 1.5f);
                Assert.Equal(n < gone, match.Pathfinder.IsStraightWalkable(place - beside, place + beside));
                Assert.Equal(n < gone, match.CheckPlacement(SideId.Orange, TestMatches.Station, place + new Vector3(1f, 0f, 0f)).Rejection != PlacementRejection.BlockedByDeposit);
                Vector3 off = match.GetUnit(walkers[fallen[n]]).Position - place;
                Assert.True(n < gone || System.MathF.Max(System.MathF.Abs(off.X), System.MathF.Abs(off.Z)) >= 1f, $"a Unit is inside tree {fallen[n]}");
            }
        }

        TestMatches.RunTicks(match, TickRate.TicksPerSecond);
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
