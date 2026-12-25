using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.MapGeneration;
using NexusClash.Simulation.Matches;
using NexusClash.Simulation.Navigation;
using NexusClash.Simulation.Orders;
using NexusClash.Simulation.Tests.Factions;
using NexusClash.Simulation.Tests.Shared;
using NexusClash.Simulation.Units;
using Xunit;

namespace NexusClash.Simulation.Tests.Heroes;

/// <summary>What Auntie Fizz throws and rolls: Sticky Bomb and Fire in the Hole.</summary>
public sealed class FizzBombTests
{
    [Fact]
    public void AStickyBombGoesOffAfterThreeSecondsWhereverItsUnitHasGone()
    {
        (Match match, EntityId hero) = With();
        EntityId target = Enemy(match, 6f);
        EntityId leftBehind = Enemy(match, 6f, 1f);
        EntityId there = Enemy(match, 12f, 7.5f);
        EntityId friend = SnaggletoothStage.Unit(match, ShippedSnaggletooths.Worker, 12f, 4.6f);

        TestHeroes.MustCast(match, hero, AbilitySlot.FirstCombat, target: target);
        Assert.True(TestOrders.Move(match, [target], new Vector3(12f, 0f, 6f)).Succeeded);
        TestHeroes.RunSeconds(match, 2.9f);
        Assert.Equal((80, 80), (HpOf(match, target), HpOf(match, there)));

        List<TickEvent> events = SnaggletoothStage.Events(match, 0.2f);

        Assert.Equal((10, 45), (HpOf(match, target), HpOf(match, there)));
        Assert.Equal((80, 80), (HpOf(match, leftBehind), HpOf(match, friend)));
        Assert.Equal(2f, Assert.Single(events.OfType<AbilityBlast>()).Radius);
        Assert.Empty(match.AbilityAreas);
    }

    [Fact]
    public void ABombWhoseUnitDiesGoesOffWhereItFell()
    {
        (Match match, EntityId hero) = With();
        EntityId target = Enemy(match, 6f);
        EntityId beside = Enemy(match, 6f, 1.5f);
        TestHeroes.MustCast(match, hero, AbilitySlot.FirstCombat, target: target);
        TestHeroes.Kill(match, target, SideId.Orange);

        TestHeroes.RunSeconds(match, 3.1f);

        Assert.Equal(45, HpOf(match, beside));
    }

    [Fact]
    public void ABombGoesOffInsideTheBuildingItsUnitWentInto()
    {
        (Match match, EntityId hero) = With();
        EntityId workshop = SnaggletoothStage.Building(match, ShippedSnaggletooths.ScrapWorkshop, 10f, 0f, SideId.Orange);
        EntityId target = Enemy(match, 7.2f);
        int hp = match.GetBuilding(workshop).Hp;
        TestHeroes.MustCast(match, hero, AbilitySlot.FirstCombat, target: target);
        Assert.True(TestOrders.For(match, MatchOrderKind.Crew, [target], workshop).Succeeded);
        Assert.True(TestMatches.RunUntil(match, () => match.UnitsInside.Count == 1, 2f));

        TestHeroes.RunSeconds(match, 3f);

        Assert.Equal(10, Assert.Single(match.UnitsInside).Hp);
        Assert.Equal(hp - 35, match.GetBuilding(workshop).Hp);
    }

    [Fact]
    public void ABombGoesOffAfterSheIsDead()
    {
        (Match match, EntityId hero) = With();
        EntityId target = Enemy(match, 6f);
        TestHeroes.MustCast(match, hero, AbilitySlot.FirstCombat, target: target);
        TestHeroes.Kill(match, hero);

        TestHeroes.RunSeconds(match, 3.1f);

        Assert.Equal(10, HpOf(match, target));
    }

    [Fact]
    public void AStickyBombNeedsAnEnemyUnitInReachAndItsCooldown()
    {
        (Match match, EntityId hero) = With();
        EntityId far = Enemy(match, 8.5f);
        EntityId near = Enemy(match, 8.1f, 0f);
        EntityId own = SnaggletoothStage.Unit(match, ShippedSnaggletooths.Worker, 2f);
        EntityId hovel = SnaggletoothStage.Building(match, ShippedSnaggletooths.Hovel, 0f, 5f, SideId.Orange);

        OrderRejection Refused(EntityId target) => TestHeroes.Cast(match, hero, AbilitySlot.FirstCombat, target: target).Rejection;
        Assert.Equal(OrderRejection.OutOfCastRange, Refused(far));
        Assert.Equal(OrderRejection.FriendlyTarget, Refused(own));
        Assert.Equal(OrderRejection.InvalidTarget, Refused(hovel));
        TestHeroes.MustCast(match, hero, AbilitySlot.FirstCombat, target: near);
        TestHeroes.RunSeconds(match, 13.5f);
        Assert.Equal(OrderRejection.AbilityNotReady, Refused(near));
        TestHeroes.RunSeconds(match, 0.6f);
        Assert.Equal(OrderRejection.None, Refused(near));
    }

    [Fact]
    public void ABarrelRollsSixMetresASecondAndBlowsUpOnTheFirstEnemy()
    {
        (Match match, EntityId hero) = With();
        EntityId friend = SnaggletoothStage.Unit(match, ShippedSnaggletooths.Worker, 4f);
        EntityId first = Enemy(match, 9f);
        EntityId behind = Enemy(match, 10.5f);
        EntityId further = Enemy(match, 13f);

        TestHeroes.MustCast(match, hero, AbilitySlot.SecondCombat, new Vector3(3f, 0f, 0f));
        TestHeroes.RunSeconds(match, 1f);
        Assert.InRange(Assert.Single(match.AbilityAreas).Position.X, 5.9f, 6.3f);

        AbilityBlast blast = Assert.Single(SnaggletoothStage.Events(match, 1f).OfType<AbilityBlast>());

        Assert.InRange(blast.Position.X, 8.3f, 8.65f); // Where it touches the first.
        Assert.Equal((20, 20, 80, 80), (HpOf(match, first), HpOf(match, behind), HpOf(match, further), HpOf(match, friend)));
        Assert.Empty(match.AbilityAreas);
    }

    [Fact]
    public void ABarrelThatMeetsNothingIsLostAfterFourteenMetres()
    {
        (Match match, EntityId hero) = With();
        EntityId beyond = Enemy(match, 14.9f);
        EntityId beside = Enemy(match, 8f, 1f);

        TestHeroes.MustCast(match, hero, AbilitySlot.SecondCombat, new Vector3(3f, 0f, 0f));
        List<TickEvent> events = SnaggletoothStage.Events(match, 3f);

        Assert.Empty(events.OfType<AbilityBlast>());
        Assert.Empty(match.AbilityAreas);
        Assert.Equal((80, 80), (HpOf(match, beyond), HpOf(match, beside)));
        Assert.Equal(OrderRejection.AbilityNotReady, TestHeroes.Cast(match, hero, AbilitySlot.SecondCombat, new Vector3(3f, 0f, 0f)).Rejection);
    }

    [Theory]
    [InlineData(SideId.Cyan)]
    [InlineData(SideId.Orange)]
    public void ABarrelBlowsUpOnAnyBuilding(SideId owner)
    {
        (Match match, EntityId hero) = With();
        EntityId hovel = SnaggletoothStage.Building(match, ShippedSnaggletooths.Hovel, 8.5f, 0.5f, owner);
        EntityId enemy = Enemy(match, 7f, 2.4f);
        int hp = match.GetBuilding(hovel).Hp;

        TestHeroes.MustCast(match, hero, AbilitySlot.SecondCombat, new Vector3(3f, 0f, 0f));
        TestHeroes.RunSeconds(match, 2f);

        Assert.Equal(20, HpOf(match, enemy));
        Assert.Equal(owner == SideId.Orange ? hp - 60 : hp, match.GetBuilding(hovel).Hp);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void ABarrelBlowsUpAtACliffOrAnObstacle(bool cliff)
    {
        GeneratedMap map = cliff ? TestElevationMaps.TwoLevelMap(withRamp: false) : MapWithARock();
        MatchStartSettings settings = new(MatchFormat.OneVsOne, 7) { Map = map, FogOfWar = false, Factions = [ShippedSnaggletooths.Id, ShippedSnaggletooths.Id] };
        Match match = new(settings, ShippedDefinitions.For(ShippedSnaggletooths.Id), new DotRecastPathfinder(map.Terrain));
        EntityId hero = match.SpawnUnit(SideId.Cyan, ShippedHeroes.Fizz, new Vector3(-8f, 0f, 10f));

        TestHeroes.MustCast(match, hero, AbilitySlot.SecondCombat, new Vector3(0f, 0f, 10f));
        AbilityBlast blast = Assert.Single(SnaggletoothStage.Events(match, 3f).OfType<AbilityBlast>());

        Assert.InRange(blast.Position.X, -0.9f, 0f);
    }

    private static GeneratedMap MapWithARock()
    {
        var terrain = MapTerrain.CreateFlat(64, 64);
        return new GeneratedMap(new MapSettings(MapShape.Square, 64, 64), 1, 0, terrain, new Vector3(-20f, 0f, -20f), new Vector3(20f, 0f, -20f), [],
            obstacles: [new GeneratedObstacle(new Vector3(1f, 0f, 10f), new Vector3(2f, 2f, 2f))]);
    }

    private static (Match Match, EntityId Hero) With()
    {
        Match match = SnaggletoothStage.OnFlatGround();
        return (match, SnaggletoothStage.Unit(match, ShippedHeroes.Fizz, 0f));
    }

    private static EntityId Enemy(Match match, float x, float z = 0f) => SnaggletoothStage.Unit(match, ShippedSnaggletooths.Worker, x, z, SideId.Orange);

    private static int HpOf(Match match, EntityId unit) => match.TryGetUnit(unit, out UnitState found) ? found.Hp : 0;
}
