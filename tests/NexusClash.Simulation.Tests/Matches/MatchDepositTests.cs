using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using NexusClash.Simulation.Matches;
using NexusClash.Simulation.Tests.Shared;

namespace NexusClash.Simulation.Tests.Matches;

/// <summary>Deposits as Match state: one per generated Deposit, ids that are never reused, Yield and depletion.</summary>
public sealed class MatchDepositTests
{
    [Fact]
    public void MatchHoldsOneDepositPerGeneratedDepositWithItsGoodsYield()
    {
        Match match = TestMatches.OnGeneratedMap();
        int generated = match.Map!.Clusters.Sum(cluster => cluster.Deposits.Count);

        Assert.Equal(generated, match.Deposits.Count);
        Assert.All(match.Deposits, deposit => Assert.Equal(deposit.Good switch
        {
            RawResourceType.Wood => TestMatches.WoodYield,
            RawResourceType.Ore => TestMatches.OreYield,
            _ => TestMatches.CrystalYield,
        }, deposit.RemainingYield));
    }

    [Fact]
    public void DepositYieldMultiplierScalesEveryDeposit()
    {
        Match match = TestMatches.OnGeneratedMap(depositYieldMultiplier: 1.5f);

        Assert.Contains(match.Deposits, deposit => deposit.Good == RawResourceType.Wood && deposit.MaxYield == 450);
    }

    [Fact]
    public void EntityIdsStartAtOneAndIncreaseInDepositOrder()
    {
        Match match = TestMatches.OnGeneratedMap();

        Assert.Equal(1, match.Deposits[0].Id.Value);
        Assert.Equal(Enumerable.Range(1, match.Deposits.Count), match.Deposits.Select(deposit => deposit.Id.Value));
        Assert.Equal(match.Deposits.Count + 1, match.NextEntityId.Value);
        Assert.True(EntityId.None.IsNone);
        Assert.Equal(0, EntityId.None.Value);
    }

    [Fact]
    public void ExtractingTakesYieldUntilTheDepositIsDepletedButKeptAtZero()
    {
        Match match = TestMatches.OnFlatGround();
        EntityId id = match.AddDeposit(RawResourceType.Ore, new Vector3(4f, 0f, 4f), 5);

        Assert.Equal(3, match.ExtractFromDeposit(id, 3));
        Assert.Equal(2, match.ExtractFromDeposit(id, 3));
        Assert.Equal(0, match.ExtractFromDeposit(id, 3));

        DepositState deposit = match.GetDeposit(id);
        Assert.True(deposit.IsDepleted);
        Assert.Equal(0, deposit.RemainingYield);
        Assert.Contains(deposit, match.Deposits);
    }

    [Fact]
    public void DepositsAreObstaclesUntilDepleted()
    {
        Match match = TestMatches.OnFlatGround();
        EntityId id = match.AddDeposit(RawResourceType.Wood, new Vector3(4f, 0f, 4f), 1);
        int version = match.Pathfinder.NavigationVersion;
        Assert.True(match.Pathfinder.Obstacles.ContainsKey(id.Value));

        match.ExtractFromDeposit(id, 1);

        Assert.False(match.Pathfinder.Obstacles.ContainsKey(id.Value));
        Assert.True(match.Pathfinder.NavigationVersion > version);
    }

    [Fact]
    public void IdsAreNeverReusedAfterARestore()
    {
        Match match = TestMatches.OnFlatGround();
        SimulationKeyframe keyframe = match.CaptureKeyframe();
        EntityId first = match.AddDeposit(RawResourceType.Wood, new Vector3(4f, 0f, 4f), 10);

        match.RestoreKeyframe(keyframe);
        EntityId second = match.AddDeposit(RawResourceType.Wood, new Vector3(-4f, 0f, 4f), 10);

        // The keyframe holds the next id, so restoring rewinds it with the rest of the match.
        Assert.Equal(first, second);
        Assert.Equal(new List<EntityId> { second }, match.Deposits.Select(deposit => deposit.Id).ToList());
    }
}
