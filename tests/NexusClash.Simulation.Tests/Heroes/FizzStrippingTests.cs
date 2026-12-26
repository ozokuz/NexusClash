using System.Linq;
using System.Numerics;
using NexusClash.Simulation.Buildings;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Matches;
using NexusClash.Simulation.Orders;
using NexusClash.Simulation.Tests.Factions;
using NexusClash.Simulation.Tests.Shared;
using NexusClash.Simulation.Units;
using NexusClash.Simulation.Views;
using Xunit;

namespace NexusClash.Simulation.Tests.Heroes;

/// <summary>Finders Keepers: Auntie Fizz takes an enemy Construction site apart, and what ends it.</summary>
public sealed class FizzStrippingTests
{
    private static readonly StripSite _strip = ShippedDefinitions.Effect<StripSite>(ShippedHeroes.Fizz);
    private static readonly BuildingRecord _workshop = ShippedDefinitions.Building(ShippedSnaggletooths.ScrapWorkshop);

    /// <summary>The Scrap her Side gets for all of the site.</summary>
    private static readonly float _refund = _workshop.Cost.Sum(good => good.Amount) * _strip.RefundShare;

    [Fact]
    public void TheSiteLosesHpAndProgressAndHerSideGetsAShareOfThatAsScrap()
    {
        (Match match, UnitState hero, BuildingState site) = With();
        BuildBy(match, site, _workshop.ConstructionSeconds / 2f);
        float progress = site.ConstructionProgress;
        TestHeroes.MustCast(match, hero.Id, AbilitySlot.Support, target: site.Id);

        TestHeroes.RunSeconds(match, 4f);

        float lost = 4f * _strip.ShareLostPerSecond;
        Assert.Equal(site.MaxHp * (1f - lost), site.Hp, 1.5f);
        Assert.Equal(progress - lost, site.ConstructionProgress, 0.01f);
        Assert.InRange(SnaggletoothStage.Goods(match).Scrap, (_refund * lost) - 1f, _refund * lost);
    }

    [Fact]
    public void InTheEndTheSiteIsGoneAndAShareOfItsCostIsHers()
    {
        (Match match, UnitState hero, BuildingState site) = With();
        TestHeroes.MustCast(match, hero.Id, AbilitySlot.Support, target: site.Id);

        TestHeroes.RunSeconds(match, (1f / _strip.ShareLostPerSecond) - 0.5f);
        Assert.True(site.IsAlive);
        TestHeroes.RunSeconds(match, 0.7f);

        Assert.False(match.TryGetBuilding(site.Id, out _));
        Assert.InRange(SnaggletoothStage.Goods(match).Scrap, _refund - 1f, _refund);
        Assert.Equal(UnitActivityKind.Idle, ActivityOf(match, hero));
    }

    [Fact]
    public void SheStopsWalkingForItAndDoesNotStepAside()
    {
        (Match match, UnitState hero, BuildingState site) = With();
        Assert.True(TestOrders.Move(match, [hero.Id], new Vector3(-20f, 0f, 0f)).Succeeded);
        TestHeroes.MustCast(match, hero.Id, AbilitySlot.Support, target: site.Id);
        Vector3 at = hero.Position;
        EntityId teammate = SnaggletoothStage.Unit(match, ShippedSnaggletooths.Worker, at.X, at.Z - 4f);
        Assert.True(TestOrders.Move(match, [teammate], at + new Vector3(0f, 0f, 4f)).Succeeded);

        TestHeroes.RunSeconds(match, 3f);

        Assert.Equal((at.X, at.Z), (hero.Position.X, hero.Position.Z));
        Assert.Equal(UnitActivityKind.Stripping, ActivityOf(match, hero));
        Assert.False(match.IsUnitIdle(hero.Id));
    }

    [Fact]
    public void ItEndsWhenSheMoves()
    {
        (Match match, UnitState hero, BuildingState site) = With();
        TestHeroes.MustCast(match, hero.Id, AbilitySlot.Support, target: site.Id);
        TestHeroes.RunSeconds(match, 1f);

        Assert.True(TestOrders.Move(match, [hero.Id], hero.Position + new Vector3(0f, 0f, 1f)).Succeeded);

        AssertEnded(match, hero, site);
    }

    [Fact]
    public void ItEndsWhenSheIsToldToAttackAndWhenSheShootsByHerself()
    {
        (Match match, UnitState hero, BuildingState site) = With();
        TestHeroes.MustCast(match, hero.Id, AbilitySlot.Support, target: site.Id);
        TestHeroes.RunSeconds(match, 1f);
        EntityId bystander = SnaggletoothStage.Unit(match, ShippedSnaggletooths.Worker, 0f, -6f, SideId.Orange);
        Assert.True(TestOrders.For(match, MatchOrderKind.Attack, [hero.Id], bystander).Succeeded);
        AssertEnded(match, hero, site);

        (match, hero, site) = With();
        TestHeroes.MustCast(match, hero.Id, AbilitySlot.Support, target: site.Id);
        TestHeroes.RunSeconds(match, 1f);
        SnaggletoothStage.Unit(match, ShippedSnaggletooths.Stabber, 0f, -6.5f, SideId.Orange);
        AssertEnded(match, hero, site);
    }

    [Theory]
    [InlineData(UnitConditionKind.Stunned)]
    [InlineData(null)]
    public void ItEndsWhenSheIsStunnedOrPushed(UnitConditionKind? condition)
    {
        MatchDefinitions shipped = ShippedDefinitions.Create();
        AffectUnits does = condition is UnitConditionKind kind
            ? TestCaster.OnEnemies(new UnitCondition(kind, 0.5f))
            : new AffectUnits(AffectedUnits.Enemies, 8f, [], [], PushMetres: 0.5f, PushSpeed: 5f);
        UnitRecord grizzik = shipped.GetUnit(ShippedHeroes.Grizzik);
        HeroRecord kit = grizzik.Hero! with
        {
            Abilities = [.. grizzik.Hero.Abilities.Select((ability, i) => i == (int)AbilitySlot.Support ? ability with { Effect = does } : ability)],
        };
        MatchDefinitions definitions = shipped.With(units: [.. shipped.Units.Select(unit => unit == grizzik ? unit with { Hero = kit, Weapon = null } : unit.Id == ShippedHeroes.GrizzikOnFoot ? unit with { Weapon = null } : unit)]);
        Match match = TestHeroes.Match(ShippedSnaggletooths.Id, ShippedSnaggletooths.Id, definitions: definitions);
        UnitState hero = match.GetUnit(match.SpawnUnit(SideId.Cyan, ShippedHeroes.Fizz, Vector3.Zero));
        BuildingState site = match.GetBuilding(match.AddBuilding(SideId.Orange, ShippedSnaggletooths.ScrapWorkshop, new Vector3(4f, 0f, 0f), underConstruction: true));
        EntityId enemy = match.SpawnUnit(SideId.Orange, ShippedHeroes.Grizzik, new Vector3(-4f, 0f, 0f));
        TestHeroes.MustCast(match, hero.Id, AbilitySlot.Support, target: site.Id);
        TestHeroes.RunSeconds(match, 0.5f);
        Assert.True(site.Hp < site.MaxHp);

        TestHeroes.MustCast(match, enemy, AbilitySlot.Support);

        AssertEnded(match, hero, site);
    }

    [Fact]
    public void ItEndsWhenTheSiteIsFinished()
    {
        (Match match, UnitState hero, BuildingState site) = With();
        TestHeroes.MustCast(match, hero.Id, AbilitySlot.Support, target: site.Id);
        TestHeroes.RunSeconds(match, 1f);

        Assert.True(match.FinishConstruction(site.Id));

        AssertEnded(match, hero, site);
    }

    [Fact]
    public void ItNeedsAnEnemySiteInReachAndItsCooldown()
    {
        (Match match, UnitState hero, BuildingState site) = With();
        EntityId done = SnaggletoothStage.Building(match, ShippedSnaggletooths.Hovel, 0f, 4f, SideId.Orange);
        EntityId own = match.AddBuilding(SideId.Cyan, ShippedSnaggletooths.Hovel, new Vector3(0f, 0f, -4f), underConstruction: true);
        EntityId far = match.AddBuilding(SideId.Orange, ShippedSnaggletooths.Hovel, new Vector3(-6f, 0f, 0f), underConstruction: true);

        OrderRejection Refused(EntityId target) => TestHeroes.Cast(match, hero.Id, AbilitySlot.Support, target: target).Rejection;
        Assert.Equal(OrderRejection.InvalidTarget, Refused(done));
        Assert.Equal(OrderRejection.FriendlyTarget, Refused(own));
        Assert.Equal(OrderRejection.OutOfCastRange, Refused(far));
        TestHeroes.MustCast(match, hero.Id, AbilitySlot.Support, target: site.Id);
        TestHeroes.RunSeconds(match, ShippedDefinitions.Ability(ShippedHeroes.Fizz, AbilitySlot.Support).CooldownSeconds - 1f);
        Assert.Equal(OrderRejection.AbilityNotReady, Refused(far));
        TestOrders.WalkTo(match, hero.Id, new Vector3(-2f, 0f, 0f));
        TestHeroes.RunSeconds(match, 1f);
        Assert.Equal(OrderRejection.None, Refused(far));
        Assert.Equal(OrderRejection.AbilityNotReady, Refused(far));
    }

    private static (Match Match, UnitState Hero, BuildingState Site) With()
    {
        Match match = SnaggletoothStage.OnFlatGround();
        EntityId site = match.AddBuilding(SideId.Orange, ShippedSnaggletooths.ScrapWorkshop, new Vector3(4f, 0f, 0f), underConstruction: true);
        return (match, match.GetUnit(SnaggletoothStage.Unit(match, ShippedHeroes.Fizz, 0f)), match.GetBuilding(site));
    }

    /// <summary>One Worker builds <paramref name="site"/> for <paramref name="seconds"/> and leaves.</summary>
    private static void BuildBy(Match match, BuildingState site, float seconds)
    {
        EntityId worker = SnaggletoothStage.Unit(match, ShippedSnaggletooths.Worker, 7f, 0f, SideId.Orange);
        Assert.True(TestOrders.For(match, MatchOrderKind.Build, [worker], site.Id).Succeeded);
        Assert.True(TestMatches.RunUntil(match, () => site.ConstructionElapsed >= seconds, seconds + 3f));
        TestHeroes.Kill(match, worker, SideId.Orange);
    }

    private static UnitActivityKind ActivityOf(Match match, UnitState hero)
    {
        Assert.True(Observer.Observe(match, Viewer.Of(hero.Side)).TryGetUnit(hero.Id, out UnitView view));
        return view.Detail!.Activity.Kind;
    }

    private static void AssertEnded(Match match, UnitState hero, BuildingState site)
    {
        TestHeroes.RunSeconds(match, 0.1f);
        (int hp, int scrap) = (site.Hp, SnaggletoothStage.Goods(match).Scrap);
        TestHeroes.RunSeconds(match, 1f);
        Assert.True(site.Hp >= hp, "She still takes the site apart.");
        Assert.Equal(scrap, SnaggletoothStage.Goods(match).Scrap);
        Assert.NotEqual(UnitActivityKind.Stripping, ActivityOf(match, hero));
    }
}
