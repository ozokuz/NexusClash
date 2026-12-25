using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Goods;
using NexusClash.Simulation.Matches;
using NexusClash.Simulation.Orders;
using NexusClash.Simulation.Tests.Shared;
using NexusClash.Simulation.Units;
using NexusClash.Simulation.Views;

namespace NexusClash.Simulation.Tests.Stealing;

/// <summary>Stealing: a Unit takes Goods out of an enemy's Stockpile at one of its buildings and carries them home, again and again.</summary>
public sealed class StealingTests
{
    private static readonly Vector3 _home = new(-14f, 0f, 0f);
    private static readonly Vector3 _target = new(6f, 0f, 0f);
    private static readonly Vector3 _beside = new(2f, 0f, 0f);

    private static readonly DefinitionId _metal = new("metal");

    [Theory]
    [InlineData("station")]
    [InlineData("factory")]
    [InlineData("hq")]
    public void AThiefTakesWhatTheBuildingDealsInAndGoesBackForMore(string kind)
    {
        (DefinitionId building, DefinitionId taken) = kind switch
        {
            "station" => (TestMatches.Station, ShippedGoods.Wood),
            "factory" => (TestMatches.MetalFactory, _metal),
            _ => (TestMatches.Hq, ShippedGoods.Crystal),
        };
        DefinitionId delivered = taken == ShippedGoods.Wood ? ShippedGoods.Wood : TestThieves.Trinkets;
        Match match = Staged(building, out EntityId thief, out EntityId target);
        TestMatches.SetGoods(match, SideId.Orange, [new(ShippedGoods.Wood, 20), new(_metal, 15), new(ShippedGoods.Crystal, 40)]);
        int before = TestMatches.GoodsOf(match, SideId.Orange)[taken];

        TestThieves.StealFrom(match, thief, target);

        Assert.Equal(new StolenGoods(taken, 8, SideId.Orange), match.GetUnit(thief).Stolen);
        Assert.Equal(before - 8, TestMatches.GoodsOf(match, SideId.Orange)[taken]);
        Assert.True(TestMatches.RunUntil(match, () => TestMatches.GoodsOf(match, SideId.Cyan)[delivered] == 8, 20f));
        Assert.Null(match.GetUnit(thief).Stolen);
        Assert.True(TestMatches.RunUntil(match, () => TestMatches.GoodsOf(match, SideId.Cyan)[delivered] >= before - 8 - 7, 60f), "It did not go back for more.");
    }

    /// <summary>The Hoard of a robbed Side (#106) shrinks when the thief takes the Goods, not when they are delivered.</summary>
    [Fact]
    public void TheVictimsHoardLosesItsLevelInTheTickOfTheTheft()
    {
        MatchStartSettings settings = new(MatchFormat.OneVsOne, 7) { FogOfWar = false, MapSize = new Vector2(40f, 40f), Factions = [TestThieves.Thieves, TestHoarders.Hoarders] };
        Match match = new(settings, TestThieves.AddTo(TestHoarders.AddTo(TestMatches.Definitions())), TestMaps.FlatPathfinder(40, 40));
        match.AddBuilding(SideId.Cyan, TestThieves.Hq, _home);
        EntityId station = match.AddBuilding(SideId.Orange, TestMatches.Station, _target);
        EntityId thief = match.SpawnUnit(SideId.Cyan, TestThieves.Filcher, _beside);
        TestMatches.SetGoods(match, SideId.Orange, [new(ShippedGoods.Wood, 40)]);
        Assert.Equal(1, Level());

        TestThieves.StealFrom(match, thief, station);

        Assert.Equal(0, Level());

        int Level() => Assert.Single(Observer.Observe(match, Viewer.Of(SideId.Cyan)).SideOf(SideId.Orange)!.RuleStates).Measures[0].Amount;
    }

    [Fact]
    public void WithNothingToTakeItWaitsAndTakesWhatComes()
    {
        Match match = Staged(TestMatches.Station, out EntityId thief, out EntityId station);
        TestMatches.SetGoods(match, SideId.Orange, [new(ShippedGoods.Ore, 50)]);
        Assert.True(TestOrders.For(match, MatchOrderKind.Steal, [thief], station).Succeeded);

        TestMatches.RunTicks(match, 8 * TickRate.TicksPerSecond);
        Assert.Null(match.GetUnit(thief).Stolen);
        Assert.Equal(StealingPhase.Robbing, match.GetUnit(thief).Stealing!.Phase);

        TestMatches.SetGoods(match, SideId.Orange, [new(ShippedGoods.Wood, 5)]);
        TestMatches.RunTicks(match, 1);
        Assert.Equal(new StolenGoods(ShippedGoods.Wood, 5, SideId.Orange), match.GetUnit(thief).Stolen);
    }

    [Fact]
    public void AHitStartsTheTimeBesideTheBuildingOver()
    {
        Match match = Staged(TestMatches.Station, out EntityId thief, out EntityId station);
        TestMatches.SetGoods(match, SideId.Orange, [new(ShippedGoods.Wood, 50)]);
        Assert.True(TestOrders.For(match, MatchOrderKind.Steal, [thief], station).Succeeded);
        Assert.True(TestMatches.RunUntil(match, () => match.GetUnit(thief).Stealing!.Seconds > TestThieves.Seconds - 0.5f, 10f));

        TestDamage.Deal(match, thief, 1);
        TestMatches.RunTicks(match, (int)((TestThieves.Seconds - 0.5f) * TickRate.TicksPerSecond));
        Assert.Null(match.GetUnit(thief).Stolen);

        Assert.True(TestMatches.RunUntil(match, () => match.GetUnit(thief).Stolen != null, 1f));
    }

    [Theory]
    [InlineData(false, SideId.Orange)]
    [InlineData(true, SideId.Orange)]
    [InlineData(true, SideId.Cyan)]
    public void AThiefThatDiesLeavesEveryGoodWithItsOwner(bool onTheWayBack, SideId killer)
    {
        Match match = Staged(TestMatches.Station, out EntityId thief, out EntityId station);
        TestMatches.SetGoods(match, SideId.Orange, [new(ShippedGoods.Wood, 50)]);
        if (onTheWayBack)
        {
            TestThieves.StealFrom(match, thief, station);
            TestMatches.RunTicks(match, 30);
            Assert.Equal(42, TestMatches.GoodsOf(match, SideId.Orange)[ShippedGoods.Wood]);
        }
        else
        {
            Assert.True(TestOrders.For(match, MatchOrderKind.Steal, [thief], station).Succeeded);
        }

        if (killer == SideId.Cyan)
        {
            TestMatches.Order(match, SideId.Cyan, MatchOrder.DebugDestroy(SideId.Cyan, thief));
        }
        else
        {
            TestDamage.Destroy(match, thief);
        }

        Assert.False(match.TryGetUnit(thief, out _));
        Assert.Equal(50, TestMatches.GoodsOf(match, SideId.Orange)[ShippedGoods.Wood]);
        Assert.Equal(0, TestMatches.GoodsOf(match, SideId.Cyan)[ShippedGoods.Wood]);
    }

    [Fact]
    public void NoGoodIsMadeOrLostWhileThievesComeAndGo()
    {
        Match match = Staged(TestMatches.Station, out EntityId thief, out EntityId station);
        EntityId second = match.SpawnUnit(SideId.Cyan, TestThieves.Filcher, _beside + new Vector3(0f, 0f, 2f));
        TestMatches.SetGoods(match, SideId.Orange, [new(ShippedGoods.Wood, 45)]);
        Assert.True(TestOrders.For(match, MatchOrderKind.Steal, [thief, second], station).Succeeded);

        for (int i = 0; i < 40 * TickRate.TicksPerSecond; i++)
        {
            TestMatches.RunTicks(match, 1);
            Assert.Equal(45, TestThieves.TotalOf(match, ShippedGoods.Wood));
        }

        Assert.True(TestMatches.GoodsOf(match, SideId.Cyan)[ShippedGoods.Wood] >= 32);
    }

    [Fact]
    public void AtMostThreeRobABuildingAtOnceAndTheNextTakesItsTurn()
    {
        Match match = Staged(TestMatches.Station, out EntityId first, out EntityId station);
        EntityId[] thieves = [first, .. Enumerable.Range(1, 4).Select(i => match.SpawnUnit(SideId.Cyan, TestThieves.Filcher, _beside + new Vector3(-i, 0f, 0f)))];
        TestMatches.SetGoods(match, SideId.Orange, [new(ShippedGoods.Wood, 500)]);
        Assert.True(TestOrders.For(match, MatchOrderKind.Steal, thieves, station).Succeeded);

        int most = 0;
        bool waited = false;
        Assert.True(TestMatches.RunUntil(match, () =>
        {
            most = System.Math.Max(most, match.Units.Count(unit => unit.Stealing!.Phase == StealingPhase.Robbing));
            waited |= match.Units.Any(unit => unit.Stealing!.Phase == StealingPhase.WaitingForTurn);
            return TestMatches.GoodsOf(match, SideId.Cyan)[ShippedGoods.Wood] >= 8 * thieves.Length;
        }, 60f));
        Assert.Equal(3, most);
        Assert.True(waited);
    }

    [Fact]
    public void AThiefWithAnotherOrderKeepsWhatItCarriesUntilItBringsItToAStall()
    {
        Match match = Staged(TestMatches.Station, out EntityId thief, out EntityId station);
        EntityId stall = match.AddBuilding(SideId.Cyan, TestThieves.Stall, new Vector3(0f, 0f, 14f));
        TestMatches.SetGoods(match, SideId.Orange, [new(ShippedGoods.Wood, 50)]);
        TestThieves.StealFrom(match, thief, station);

        TestOrders.WalkTo(match, thief, new Vector3(0f, 0f, -10f));
        Assert.Equal(8, match.GetUnit(thief).Stolen!.Value.Amount);
        Assert.Equal(OrderRejection.NotAStation, TestOrders.For(match, MatchOrderKind.DeliverCargo, [thief], match.AddBuilding(SideId.Cyan, TestMatches.Station, new Vector3(-14f, 0f, 14f))).Rejection);
        Assert.True(TestOrders.For(match, MatchOrderKind.DeliverCargo, [thief], stall).Succeeded);

        Assert.True(TestMatches.RunUntil(match, () => match.IsUnitIdle(thief), 20f));
        Assert.Equal(8, TestMatches.GoodsOf(match, SideId.Cyan)[ShippedGoods.Wood]);
        Assert.Equal(OrderRejection.NoCargo, TestOrders.For(match, MatchOrderKind.DeliverCargo, [thief], stall).Rejection);
    }

    [Fact]
    public void AThiefThatRetrainsHandsInWhatItCarries()
    {
        Match match = Staged(TestMatches.MetalFactory, out EntityId thief, out EntityId factory);
        EntityId den = match.AddBuilding(SideId.Cyan, TestThieves.Den, new Vector3(0f, 0f, 10f));
        TestMatches.SetGoods(match, SideId.Orange, [new(_metal, 50)]);
        TestThieves.StealFrom(match, thief, factory);

        TestMatches.Order(match, SideId.Cyan, MatchOrder.Retrain(SideId.Cyan, [thief], den, TestThieves.Hook));

        Assert.True(TestMatches.RunUntil(match, () => match.TryGetUnit(thief, out UnitState unit) && unit.Definition == TestThieves.Hook, 20f));
        Assert.Null(match.GetUnit(thief).Stolen);
        Assert.Equal(8, TestMatches.GoodsOf(match, SideId.Cyan)[TestThieves.Trinkets]);
    }

    [Fact]
    public void AStealOrderIsTheLastOfAQueue()
    {
        Match match = Staged(TestMatches.Station, out EntityId thief, out EntityId station);
        TestMatches.SetGoods(match, SideId.Orange, [new(ShippedGoods.Wood, 50)]);
        Assert.True(TestOrders.Move(match, [thief], new Vector3(0f, 0f, -8f)).Succeeded);

        Assert.True(TestOrders.Queue(match, MatchOrderKind.Steal, [thief], station).Succeeded);
        Assert.Equal(OrderRejection.AfterLoopingOrder, TestOrders.Queue(match, MatchOrderKind.Move, [thief], point: _home).Rejection);
        Assert.True(TestMatches.RunUntil(match, () => match.GetUnit(thief).Stolen != null, 20f));
        Assert.Equal(OrderRejection.AfterLoopingOrder, TestOrders.Queue(match, MatchOrderKind.Move, [thief], point: _home).Rejection);
    }

    [Fact]
    public void InATeamMatchOnlyAVisibleFinishedEnemyBuildingWithGoodsCanBeRobbed()
    {
        // Cyan and Orange are one Team; Lime and Magenta the other.
        Match match = TestThieves.OnFlatGround(MatchFormat.TwoVsTwo, fogOfWar: true);
        EntityId thief = match.SpawnUnit(SideId.Cyan, TestThieves.Filcher, _beside);
        EntityId fighter = match.SpawnUnit(SideId.Cyan, TestThieves.Hook, _beside + new Vector3(0f, 0f, 1f));
        EntityId own = match.AddBuilding(SideId.Cyan, TestMatches.Station, new Vector3(0f, 0f, 6f));
        EntityId allied = match.AddBuilding(SideId.Orange, TestMatches.Station, new Vector3(0f, 0f, -6f));
        EntityId enemy = match.AddBuilding(SideId.Lime, TestMatches.Station, _target);
        EntityId turret = match.AddBuilding(SideId.Magenta, TestMatches.Shed, new Vector3(6f, 0f, 6f));
        EntityId site = match.AddBuilding(SideId.Magenta, TestMatches.Station, new Vector3(6f, 0f, -6f), underConstruction: true);
        EntityId hidden = match.AddBuilding(SideId.Magenta, TestMatches.Station, new Vector3(18f, 0f, 18f));
        match.Fog.Refresh();

        OrderRejection Try(EntityId target, EntityId? by = null) => TestOrders.For(match, MatchOrderKind.Steal, [by ?? thief], target).Rejection;

        Assert.Equal(OrderRejection.FriendlyTarget, Try(own));
        Assert.Equal(OrderRejection.FriendlyTarget, Try(allied));
        Assert.Equal(OrderRejection.NothingToSteal, Try(turret));
        Assert.Equal(OrderRejection.NotOperational, Try(site));
        Assert.Equal(OrderRejection.TargetNotVisible, Try(hidden));
        Assert.Equal(OrderRejection.TargetNotVisible, Try(new EntityId(9_999)));
        Assert.Equal(OrderRejection.CannotSteal, Try(enemy, fighter));
        Assert.Equal(OrderRejection.None, Try(enemy));
    }

    [Fact]
    public void AVictimDefeatedMeanwhileCantBeRobbedAgainButTheThiefDeliversWhatItCarries()
    {
        Match match = TestThieves.OnFlatGround(MatchFormat.TwoVsTwo);
        match.AddBuilding(SideId.Cyan, TestThieves.Hq, _home);
        match.AddBuilding(SideId.Magenta, TestMatches.Hq, new Vector3(14f, 0f, 14f));
        EntityId station = match.AddBuilding(SideId.Lime, TestMatches.Station, _target);
        EntityId thief = match.SpawnUnit(SideId.Cyan, TestThieves.Filcher, _beside);
        TestMatches.SetGoods(match, SideId.Lime, [new(ShippedGoods.Wood, 50)]);
        int total = TestThieves.TotalOf(match, ShippedGoods.Wood);
        TestThieves.StealFrom(match, thief, station);

        TestMatches.Order(match, SideId.Lime, MatchOrder.Surrender(SideId.Lime));
        TestMatches.RunTicks(match, 2);
        Assert.True(match.IsDefeated(SideId.Lime));
        Assert.False(match.Outcome.IsOver);

        Assert.True(TestMatches.RunUntil(match, () => match.IsUnitIdle(thief), 20f));
        Assert.Equal(8, TestMatches.GoodsOf(match, SideId.Cyan)[ShippedGoods.Wood]);
        Assert.Equal(total, TestThieves.TotalOf(match, ShippedGoods.Wood));
        Assert.Equal(OrderRejection.TargetNotVisible, TestOrders.For(match, MatchOrderKind.Steal, [thief], station).Rejection);
    }

    [Fact]
    public void AWeaponThatDrainsTakesFromTheMagazineItHits()
    {
        Match match = TestThieves.OnFlatGround();
        EntityId hook = match.SpawnUnit(SideId.Cyan, TestThieves.Hook, Vector3.Zero);
        EntityId robot = match.SpawnUnit(SideId.Orange, TestMatches.CombatRobot, new Vector3(1.2f, 0f, 0f));
        match.SetAmmo(robot, 5);
        Assert.True(TestOrders.For(match, MatchOrderKind.Attack, [hook], robot).Succeeded);

        List<int> ammo = [];
        for (int i = 0; i < 4 * TickRate.TicksPerSecond; i++)
        {
            int hp = match.GetUnit(robot).Hp;
            int before = match.GetUnit(robot).Weapon!.Ammo;
            int shots = ScenarioKeyframes.Step(match).Events.OfType<ShotFired>().Count(shot => shot.Shooter == robot);
            if (match.GetUnit(robot).Hp < hp)
            {
                ammo.Add(before - shots - match.GetUnit(robot).Weapon!.Ammo);
            }
        }

        Assert.Equal(TestThieves.Drain, ammo[0]);
        Assert.Equal(0, match.GetUnit(robot).Weapon!.Ammo);
    }

    [Fact]
    public void AMatchNarrowedToTheThievesKeepsWhatTheyMakeOfStolenGoods()
    {
        MatchDefinitions narrowed = TestThieves.AddTo(TestMatches.Definitions()).ReachableBy([TestThieves.Thieves], []);

        Assert.Contains(TestThieves.Trinkets, narrowed.GoodsUsedBy(narrowed.GetFaction(TestThieves.Thieves)));
    }

    private static Match Staged(DefinitionId building, out EntityId thief, out EntityId target)
    {
        Match match = TestThieves.OnFlatGround();
        match.AddBuilding(SideId.Cyan, TestThieves.Hq, _home);
        match.AddBuilding(SideId.Orange, TestMatches.Hq, new Vector3(14f, 0f, 14f));
        target = match.AddBuilding(SideId.Orange, building, _target);
        thief = match.SpawnUnit(SideId.Cyan, TestThieves.Filcher, _beside);
        return match;
    }
}
