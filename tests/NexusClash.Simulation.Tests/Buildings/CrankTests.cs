using System.Linq;
using System.Numerics;
using NexusClash.Simulation.Buildings;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Goods;
using NexusClash.Simulation.Matches;
using NexusClash.Simulation.Orders;
using NexusClash.Simulation.Tests.Shared;
using Xunit;

namespace NexusClash.Simulation.Tests.Buildings;

/// <summary>Cranking: what a building gains and loses by it, and the explosion at the end.</summary>
public sealed class CrankTests
{
    private static readonly Vector3 _ground = new(-8f, 0f, 0f);

    private static EntityId Building(Match match, DefinitionId definition, Vector3? at = null, SideId side = SideId.Cyan) =>
        match.AddBuilding(side, definition, at ?? _ground);

    private static OrderOutcome Crank(Match match, EntityId building, bool on = true) =>
        TestOrders.OnBuilding(match, MatchOrderKind.SetCranked, building, on ? 1 : 0);

    private static int HpOf(Match match, EntityId building) => match.GetBuilding(building).Hp;

    private static void RunSeconds(Match match, float seconds) => TestMatches.RunTicks(match, (int)System.MathF.Round(seconds * TickRate.TicksPerSecond));

    [Fact]
    public void ACrankedBuildingLosesThreePercentOfItsHpEachSecond()
    {
        Match match = TestTinkers.OnFlatGround();
        EntityId yard = Building(match, TestTinkers.Scrapyard); // 200 HP.

        Assert.True(Crank(match, yard).Succeeded);
        RunSeconds(match, 10f);

        Assert.True(match.GetBuilding(yard).IsCranked);
        Assert.InRange(HpOf(match, yard), 139, 140);
    }

    [Fact]
    public void TurnedOffItKeepsItsHpAndHealsAfterTheUsualWait()
    {
        Match match = TestTinkers.OnFlatGround();
        EntityId yard = Building(match, TestTinkers.Scrapyard);
        Crank(match, yard);
        RunSeconds(match, 10f);

        Assert.True(Crank(match, yard, on: false).Succeeded);
        int hp = HpOf(match, yard);
        RunSeconds(match, 4.5f);
        Assert.Equal(hp, HpOf(match, yard));
        RunSeconds(match, 5.5f);

        // 5 s after the last loss it heals 2% of 200 each second.
        Assert.InRange(HpOf(match, yard), hp + 18, hp + 21);
    }

    [Fact]
    public void WhoCanBeCrankedAndWhen()
    {
        Match match = TestTinkers.OnFlatGround();
        EntityId hq = Building(match, TestTinkers.Hq, new Vector3(12f, 0f, 12f));
        EntityId shack = Building(match, TestTinkers.Shack);
        EntityId site = match.AddBuilding(SideId.Cyan, TestTinkers.Shack, _ground + new Vector3(0f, 0f, 8f), underConstruction: true);

        Assert.Equal(OrderRejection.CannotCrank, Crank(match, hq).Rejection);
        Assert.Equal(OrderRejection.NotOperational, Crank(match, site).Rejection);
        Assert.Equal(OrderRejection.AlreadySet, Crank(match, shack, on: false).Rejection);
        Assert.Equal(OrderRejection.NotOwned, TestOrders.OnBuilding(match, MatchOrderKind.SetCranked, SideId.Orange, shack, 1).Rejection);
        Assert.True(Crank(match, shack).Succeeded);
        Assert.Equal(OrderRejection.AlreadySet, Crank(match, shack).Rejection);
    }

    [Fact]
    public void TakingItDownTurnsTheCrankOff()
    {
        Match match = TestTinkers.OnFlatGround();
        EntityId shack = Building(match, TestTinkers.Shack);
        EntityId other = Building(match, TestTinkers.Shack, _ground + new Vector3(4f, 0f, 0f));
        Crank(match, shack);

        // Wearing down is no attack, so it doesn't stand in the way.
        RunSeconds(match, 2f);
        Assert.True(TestOrders.OnBuilding(match, MatchOrderKind.Deconstruct, shack).Succeeded);
        Assert.False(match.GetBuilding(shack).IsCranked);

        Crank(match, other);
        EntityId bystander = match.SpawnUnit(SideId.Cyan, TestTinkers.Tinker, _ground + new Vector3(6.5f, 0f, 0f));
        Assert.True(TestOrders.OnBuilding(match, MatchOrderKind.Demolish, other).Succeeded);
        Assert.False(match.TryGetBuilding(other, out _));
        Assert.Equal(80, match.GetUnit(bystander).Hp);
    }

    [Fact]
    public void AFactoryMakesTwiceAsMuch()
    {
        Match match = TestTinkers.OnFlatGround();
        TestMatches.SetGoods(match, SideId.Cyan, TestTinkers.Goods(wood: 50, ore: 50));
        EntityId yard = Building(match, TestTinkers.Scrapyard); // 2 Scrap per 4 s.
        Crank(match, yard);

        RunSeconds(match, 20.5f);

        Assert.Equal(20, match.Goods.Available(SideId.Cyan, GoodsContext.SideWide, TestTinkers.Scrap));
    }

    [Fact]
    public void AProductionBuildingBuildsAndRetrainsTwiceAsFast()
    {
        Match match = TestTinkers.OnFlatGround();
        Building(match, TestTinkers.Hq, new Vector3(12f, 0f, 12f));
        TestMatches.SetGoods(match, SideId.Cyan, TestTinkers.Goods(ore: 50, scrap: 50));
        EntityId pit = Building(match, TestTinkers.Pit);
        Crank(match, pit);
        TestOrders.Enqueue(match, SideId.Cyan, pit, TestTinkers.Bruiser); // 3 s.

        RunSeconds(match, 1.6f);
        Assert.Contains(match.Units, unit => unit.Definition == TestTinkers.Bruiser);

        EntityId tinker = match.SpawnUnit(SideId.Cyan, TestTinkers.Tinker, _ground + new Vector3(-2.5f, 0f, 0f));
        TestMatches.Order(match, SideId.Cyan, MatchOrder.Retrain(SideId.Cyan, [tinker], pit, TestTinkers.Shiv)); // 2 s.
        RunSeconds(match, 1.2f);
        Assert.Equal(TestTinkers.Shiv, match.GetUnit(tinker).Definition);
    }

    [Fact]
    public void HousingBringsPeopleTwiceAsOften()
    {
        Match match = TestTinkers.OnFlatGround();
        Building(match, TestTinkers.Hq, new Vector3(12f, 0f, 12f));
        EntityId shack = Building(match, TestTinkers.Shack); // One per 6 s.
        Crank(match, shack);

        RunSeconds(match, 9.5f);

        Assert.Equal(3, match.Units.Count);
    }

    [Fact]
    public void ADefenceBuildingShootsTwiceAsOften()
    {
        Match match = TestTinkers.OnFlatGround();
        TestMatches.SetGoods(match, SideId.Cyan, TestTinkers.Goods(scrap: 50));
        EntityId post = Building(match, TestTinkers.Post); // 1 damage per 2 s.
        EntityId target = match.SpawnUnit(SideId.Orange, TestDamage.Wrecker, _ground + new Vector3(0f, 0f, 8f));
        match.SetAmmo(target, 0);
        Crank(match, post);
        int before = match.GetUnit(target).Hp;

        RunSeconds(match, 10.2f);

        Assert.InRange(before - match.GetUnit(target).Hp, 10, 11);
    }

    [Fact]
    public void WithNoHpLeftItExplodesAndHurtsEveryoneNear()
    {
        Match match = TestTinkers.OnFlatGround();
        EntityId shack = Building(match, TestTinkers.Shack);
        BuildingState state = match.GetBuilding(shack);
        Vector3 edge = state.Position + new Vector3(state.Footprint.X / 2f, 0f, 0f);
        EntityId own = match.SpawnUnit(SideId.Cyan, TestTinkers.Tinker, edge + new Vector3(1f, 0f, 0f));
        EntityId enemy = match.SpawnUnit(SideId.Orange, TestMatches.Worker, edge + new Vector3(3.1f, 0f, 1f)); // Its own edge is 2.85 m off.
        EntityId beyond = match.SpawnUnit(SideId.Orange, TestMatches.Worker, edge + new Vector3(3.4f, 0f, -1f));
        EntityId ownStation = Building(match, TestMatches.Station, state.Position - new Vector3(6f, 0f, 0f)); // 3 m from edge to edge.
        EntityId farStation = Building(match, TestMatches.Station, state.Position + new Vector3(0f, 0f, 7f));
        Crank(match, shack);

        Assert.True(TestMatches.RunUntil(match, () => !match.TryGetBuilding(shack, out _), 34f));

        // It lasted a third of a hundred seconds.
        Assert.InRange(match.Tick * TickRate.TickSeconds, 33f, 33.6f);
        Assert.Equal((40, 40, 80), (match.GetUnit(own).Hp, match.GetUnit(enemy).Hp, match.GetUnit(beyond).Hp));
        Assert.Equal((160, 200), (HpOf(match, ownStation), HpOf(match, farStation)));
    }

    [Fact]
    public void ACrankedBuildingShotDownExplodesTooButAPlainOneDoesNot()
    {
        foreach (bool cranked in new[] { true, false })
        {
            Match match = TestTinkers.OnFlatGround();
            EntityId shack = Building(match, TestTinkers.Shack);
            EntityId own = match.SpawnUnit(SideId.Cyan, TestTinkers.Tinker, _ground + new Vector3(2.5f, 0f, 0f));
            if (cranked)
            {
                Crank(match, shack);
            }

            TestDamage.Destroy(match, shack, _ground + new Vector3(0f, 0f, 6f));

            Assert.Equal(cranked ? 40 : 80, match.GetUnit(own).Hp);
        }
    }

    [Fact]
    public void OneExplosionSetsOffTheNext()
    {
        Match match = TestTinkers.OnFlatGround();
        EntityId first = Building(match, TestTinkers.Shack);
        EntityId second = Building(match, TestTinkers.Shack, _ground + new Vector3(5f, 0f, 0f));
        EntityId third = Building(match, TestTinkers.Shack, _ground + new Vector3(10f, 0f, 0f));
        EntityId atTheEnd = match.SpawnUnit(SideId.Cyan, TestTinkers.Tinker, _ground + new Vector3(13f, 0f, 0f));
        foreach (EntityId shack in new[] { second, third })
        {
            Crank(match, shack);
        }

        RunSeconds(match, 24f); // Under 40 of their 130 HP is left.
        Assert.InRange(HpOf(match, second), 20, 39);
        Crank(match, first);
        TestDamage.Destroy(match, first, _ground + new Vector3(0f, 0f, 6f));

        Assert.DoesNotContain(match.Buildings, building => building.Id == second || building.Id == third);
        Assert.Equal(40, match.GetUnit(atTheEnd).Hp);
    }

    [Fact]
    public void TheCrewGetsOutBeforeItGoesUp()
    {
        Match match = TestTinkers.OnFlatGround();
        TestMatches.SetGoods(match, SideId.Cyan, TestTinkers.Goods(scrap: 9));
        EntityId pit = Building(match, TestTinkers.Pit);
        EntityId tinker = match.SpawnUnit(SideId.Cyan, TestTinkers.Tinker, _ground + new Vector3(-2.5f, 0f, 0f));
        Crank(match, pit);
        RunSeconds(match, 24.3f); // 54 of 200 HP: it evacuates under a quarter.
        TestMatches.Order(match, SideId.Cyan, MatchOrder.Retrain(SideId.Cyan, [tinker], pit, TestTinkers.Shiv));
        RunSeconds(match, 0.1f);
        Assert.Contains(match.UnitsInside, unit => unit.Id == tinker);

        RunSeconds(match, 0.8f);

        Assert.Empty(match.UnitsInside);
        Assert.Equal(TestTinkers.Tinker, match.GetUnit(tinker).Definition);
        Assert.True(match.TryGetBuilding(pit, out _));
    }

    [Fact]
    public void AnExplodingHqLosesTheMatchLikeAnyOther()
    {
        MatchDefinitions definitions = TestTinkers.AddTo(TestMatches.Definitions());
        definitions = definitions.With(buildings: [.. definitions.Buildings.Select(b => b.Id == TestTinkers.Hq ? b with { Crank = TestTinkers.Crank, MaxHp = 100 } : b)]);
        Match match = TestTinkers.OnFlatGround(definitions: definitions);
        Building(match, TestTinkers.Hq);
        Building(match, TestMatches.Hq, _ground + new Vector3(18f, 0f, 0f), SideId.Orange);
        Crank(match, match.Buildings[0].Id);

        Assert.True(TestMatches.RunUntil(match, () => match.Outcome.IsOver, 40f));

        Assert.True(match.IsDefeated(SideId.Cyan));
        Assert.False(match.IsDefeated(SideId.Orange));
    }

    [Fact]
    public void AnExplodingBuildingLeavesItsScrap()
    {
        Match match = TestTinkers.OnFlatGround();
        EntityId shack = Building(match, TestTinkers.Shack);
        Crank(match, shack);

        Assert.True(TestMatches.RunUntil(match, () => !match.TryGetBuilding(shack, out _), 34f));

        Assert.Equal(7, Assert.Single(match.Piles).Amount); // A quarter of 20 Wood + 8 Scrap.
    }
}
