using System.Linq;
using System.Numerics;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Matches;
using NexusClash.Simulation.Orders;
using NexusClash.Simulation.Tests.Shared;
using Xunit;

namespace NexusClash.Simulation.Tests.Wreckage;

/// <summary>What everything destroyed near a Side with the wreckage rule leaves on the ground, and for how long.</summary>
public sealed class WreckTests
{
    private static readonly Vector3 _ground = new(-8f, 0f, 0f);

    /// <summary>A match with a Tinker standing <paramref name="distance"/> m from <see cref="_ground"/>, too far from anything else to matter.</summary>
    private static Match WithTinkerNearby(float distance = 6f, MatchFormat format = MatchFormat.OneVsOne)
    {
        Match match = TestTinkers.OnFlatGround(format);
        match.SpawnUnit(SideId.Cyan, TestTinkers.Tinker, _ground - new Vector3(0f, 0f, distance));
        return match;
    }

    private static GroundPile OnlyPile(Match match) => Assert.Single(match.Piles);

    [Fact]
    public void ADestroyedBuildingLeavesAQuarterOfAllGoodsItCost()
    {
        Match match = WithTinkerNearby();
        // 30 Wood + 20 Ore: 12.5, rounded down.
        EntityId turret = match.AddBuilding(SideId.Orange, TestMatches.Turret, _ground);
        Vector3 at = match.GetBuilding(turret).Position;

        TestDamage.Destroy(match, turret, _ground + new Vector3(0f, 0f, 5f));

        GroundPile pile = OnlyPile(match);
        Assert.Equal((TestTinkers.Scrap, 12, at), (pile.Good, pile.Amount, pile.Position));
        Assert.Equal(120f, pile.SecondsLeft, 0.1f);
    }

    [Theory]
    [InlineData("combat_robot", 25)] // 40 Ore + 10 Metal to build.
    [InlineData("test_shiv", 4)] // 9 Scrap to Retrain.
    [InlineData("test_tinker", 2)] // Comes free: the least a Unit leaves.
    public void AKilledUnitLeavesHalfOfWhatItCostToBuildOrRetrain(string unit, int scrap)
    {
        Match match = WithTinkerNearby();
        SideId side = unit == "combat_robot" ? SideId.Orange : SideId.Cyan;
        EntityId killed = match.SpawnUnit(side, new DefinitionId(unit), _ground);

        TestDamage.Destroy(match, killed, _ground + new Vector3(0f, 0f, 5f));

        Assert.Equal(scrap, OnlyPile(match).Amount);
    }

    [Theory]
    [InlineData(0.5f, 12)] // Half of a quarter of 100 Wood.
    [InlineData(0f, null)]
    public void AConstructionSiteLeavesTheShareBuiltSoFar(float progress, int? scrap)
    {
        Match match = WithTinkerNearby();
        EntityId site = match.AddBuilding(SideId.Orange, TestMatches.RobotFactory, _ground, underConstruction: true);
        if (progress > 0f)
        {
            EntityId builder = match.SpawnUnit(SideId.Orange, TestMatches.Worker, _ground + new Vector3(3f, 0f, 0f));
            TestOrders.For(match, MatchOrderKind.Build, [builder], site);
            Assert.True(TestMatches.RunUntil(match, () => match.GetBuilding(site).ConstructionProgress >= progress, 30f));
        }

        TestDamage.Destroy(match, site, _ground + new Vector3(0f, 0f, 6f));

        Assert.Equal(scrap, match.Piles.SingleOrDefault()?.Amount);
    }

    [Theory]
    [InlineData(10.2f, true)] // The Tinker's edge is 0.25 m nearer than its centre.
    [InlineData(10.4f, false)]
    public void OnlyWrecksWithinTenMetresLeaveScrap(float distance, bool leaves)
    {
        Match match = WithTinkerNearby(distance, MatchFormat.FreeForAllThree);
        EntityId robot = match.SpawnUnit(SideId.Orange, TestMatches.CombatRobot, _ground);

        TestDamage.Destroy(match, robot, _ground + new Vector3(0f, 0f, 5f), by: SideId.Lime);

        Assert.Equal(leaves, match.Piles.Count == 1);
    }

    [Fact]
    public void ABuildingOfTheSideCountsAsNearFromItsEdge()
    {
        Match match = TestTinkers.OnFlatGround(MatchFormat.FreeForAllThree);
        EntityId shack = match.AddBuilding(SideId.Cyan, TestTinkers.Shack, _ground - new Vector3(0f, 0f, 11f));
        float edge = match.GetBuilding(shack).Position.Z + 1.5f;
        EntityId near = match.SpawnUnit(SideId.Orange, TestMatches.CombatRobot, new Vector3(_ground.X, 0f, edge + 9.9f));
        EntityId far = match.SpawnUnit(SideId.Orange, TestMatches.CombatRobot, new Vector3(_ground.X, 0f, edge + 10.1f));

        TestDamage.Destroy(match, far, _ground + new Vector3(0f, 0f, 5f), by: SideId.Lime);
        Assert.Empty(match.Piles);
        TestDamage.Destroy(match, near, _ground + new Vector3(0f, 0f, 5f), by: SideId.Lime);
        OnlyPile(match);
    }

    [Fact]
    public void TheirOwnLastUnitLeavesScrapWithNobodyElseNear()
    {
        Match match = TestTinkers.OnFlatGround();
        EntityId tinker = match.SpawnUnit(SideId.Cyan, TestTinkers.Tinker, _ground);

        TestDamage.Destroy(match, tinker, _ground + new Vector3(0f, 0f, 5f));

        Assert.Equal(2, OnlyPile(match).Amount);
    }

    [Theory]
    [InlineData(MatchOrderKind.Deconstruct)]
    [InlineData(MatchOrderKind.Demolish)]
    public void TakingABuildingDownLeavesNothing(MatchOrderKind kind)
    {
        Match match = WithTinkerNearby();
        EntityId shack = match.AddBuilding(SideId.Cyan, TestTinkers.Shack, _ground);

        Assert.True(TestOrders.OnBuilding(match, kind, shack).Succeeded);

        Assert.True(TestMatches.RunUntil(match, () => !match.TryGetBuilding(shack, out _), 20f));
        Assert.Empty(match.Piles);
    }

    [Fact]
    public void AHeroLeavesNothing()
    {
        MatchDefinitions definitions = TestTinkers.AddTo(TestDamage.WithAttackers(ShippedDefinitions.Create()));
        Match match = TestTinkers.OnFlatGround(definitions: definitions);
        match.SpawnUnit(SideId.Cyan, TestTinkers.Tinker, _ground - new Vector3(0f, 0f, 6f));
        EntityId hero = match.SpawnUnit(SideId.Orange, definitions.Units.First(unit => unit.Hero != null).Id, _ground);

        TestDamage.Destroy(match, hero, _ground + new Vector3(0f, 0f, 5f));

        Assert.Empty(match.Piles);
    }

    [Fact]
    public void ThoseWhoDieInsideABuildingAddToItsPile()
    {
        Match match = WithTinkerNearby();
        TestMatches.SetGoods(match, SideId.Cyan, TestTinkers.Goods(scrap: 9));
        EntityId pit = match.AddBuilding(SideId.Cyan, TestTinkers.Pit, _ground);
        EntityId trainee = match.SpawnUnit(SideId.Cyan, TestTinkers.Tinker, _ground + new Vector3(2.5f, 0f, 0f));
        TestMatches.Order(match, SideId.Cyan, MatchOrder.Retrain(SideId.Cyan, [trainee], pit, TestTinkers.Shiv));
        Assert.True(TestMatches.RunUntil(match, () => match.UnitsInside.Count == 1, 5f));

        TestDamage.Destroy(match, pit, _ground + new Vector3(0f, 0f, 5f));

        // A quarter of 30 Wood + 20 Scrap, and the least a Unit leaves.
        Assert.Equal(12 + 2, OnlyPile(match).Amount);
    }

    [Fact]
    public void TwoSidesNearOneWreckShareItsPile()
    {
        Match match = TestTinkers.OnFlatGround(MatchFormat.FreeForAllThree, factions: [TestTinkers.Tinkers, TestFactions.Clankers, TestTinkers.Tinkers]);
        match.SpawnUnit(SideId.Cyan, TestTinkers.Tinker, _ground - new Vector3(0f, 0f, 6f));
        match.SpawnUnit(SideId.Lime, TestTinkers.Tinker, _ground - new Vector3(4f, 0f, 0f));
        EntityId robot = match.SpawnUnit(SideId.Orange, TestMatches.CombatRobot, _ground);

        TestDamage.Destroy(match, robot, _ground + new Vector3(0f, 0f, 5f));

        Assert.Equal(25, OnlyPile(match).Amount);
    }

    [Fact]
    public void APileIsGoneAfterItsTime()
    {
        Match match = WithTinkerNearby();
        EntityId robot = match.SpawnUnit(SideId.Orange, TestMatches.CombatRobot, _ground);
        TestDamage.Destroy(match, robot, _ground + new Vector3(0f, 0f, 5f));

        TestMatches.RunTicks(match, (int)(119.5f * TickRate.TicksPerSecond));
        OnlyPile(match);
        TestMatches.RunTicks(match, TickRate.TicksPerSecond);

        Assert.Empty(match.Piles);
    }

    [Fact]
    public void NothingIsLeftWhereNoSideHasTheRule()
    {
        Match match = TestMatches.OnFlatGround();
        EntityId robot = match.SpawnUnit(SideId.Orange, TestMatches.CombatRobot, _ground);

        TestDamage.Destroy(match, robot);

        Assert.Empty(match.Piles);
    }
}
