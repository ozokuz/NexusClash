using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Matches;
using NexusClash.Simulation.Orders;
using NexusClash.Simulation.Tests.Factions;
using NexusClash.Simulation.Tests.Shared;
using NexusClash.Simulation.Units;
using Xunit;

namespace NexusClash.Simulation.Tests.Heroes;

/// <summary>What Boss Grizzik does with Scrap, rockets and Cranks. His life on foot is in <see cref="GrizzikOnFootTests"/>.</summary>
public sealed class GrizzikAbilityTests
{
    private static readonly PileArmour _bolted = ShippedDefinitions.Effect<PileArmour>(ShippedHeroes.Grizzik);
    private static readonly RocketVolley _rockets = ShippedDefinitions.Effect<RocketVolley>(ShippedHeroes.Grizzik);
    private static readonly AbilityRecord _shoulders = ShippedDefinitions.Ability(ShippedHeroes.Grizzik, AbilitySlot.FirstCombat);
    private static readonly float _kickSeconds = ShippedDefinitions.Effect<KickCranks>(ShippedHeroes.Grizzik).Seconds;

    [Fact]
    public void BoltItOnMakesArmourOfTheScrapBesideHimAndSendsTheRestHome()
    {
        (Match match, UnitState hero) = With();
        match.AddPile(ShippedGoods.Scrap, new Vector3(2.5f, 0f, 0f), 20, 120f);

        TestHeroes.RunSeconds(match, 0.1f);
        Assert.Empty(match.Piles);
        Assert.Equal((20 * _bolted.ArmourPerGood, 0), (hero.Conditions.Armour, SnaggletoothStage.Goods(match).Scrap));

        int missing = _bolted.MaxArmour - hero.Conditions.Armour;
        int used = (missing + _bolted.ArmourPerGood - 1) / _bolted.ArmourPerGood;
        match.AddPile(ShippedGoods.Scrap, new Vector3(0f, 0f, -2f), used + 15, 120f);
        TestHeroes.RunSeconds(match, 0.1f);

        Assert.Equal((_bolted.MaxArmour, 15), (hero.Conditions.Armour, SnaggletoothStage.Goods(match).Scrap));
    }

    [Fact]
    public void ItsArmourTakesDamageFirstAndGrowsAgainWithMoreScrap()
    {
        (Match match, UnitState hero) = With();
        match.AddPile(ShippedGoods.Scrap, Vector3.UnitX, 10, 120f);
        TestHeroes.RunSeconds(match, 0.1f);

        TestDamage.Deal(match, hero.Id, (10 * _bolted.ArmourPerGood) + 20, from: new Vector3(0f, 0f, 6.8f)); // So far off that he doesn't get the attacker's wreck.
        Assert.Equal((hero.MaxHp - 20, 0), (hero.Hp, hero.Conditions.Armour));

        match.AddPile(ShippedGoods.Scrap, Vector3.UnitX, 10, 120f);
        TestHeroes.RunSeconds(match, 0.1f);
        Assert.Equal(10 * _bolted.ArmourPerGood, hero.Conditions.Armour);
    }

    [Fact]
    public void ShouldersFireMoreRocketsTheMoreArmourHeHas()
    {
        (Match match, UnitState hero) = With();
        Vector3 point = new(8.9f, 0f, 0f);
        Assert.Equal(_rockets.Rockets, Volley(match, hero, point).Count);

        match.AddPile(ShippedGoods.Scrap, Vector3.UnitX, 29, 120f);
        TestHeroes.RunSeconds(match, _shoulders.CooldownSeconds);
        Assert.Equal(29 * _bolted.ArmourPerGood, hero.Conditions.Armour);
        Assert.Equal(_rockets.Rockets + (29 * _bolted.ArmourPerGood / _rockets.ArmourPerRocket), Volley(match, hero, point).Count);

        match.AddPile(ShippedGoods.Scrap, Vector3.UnitX, 40, 120f);
        TestHeroes.RunSeconds(match, _shoulders.CooldownSeconds);
        Assert.Equal(_rockets.Rockets + (_bolted.MaxArmour / _rockets.ArmourPerRocket), Volley(match, hero, point).Count);
    }

    [Fact]
    public void EachRocketHurtsEnemiesCloseToWhereItLands()
    {
        (Match match, UnitState hero) = With();
        Vector3 point = new(8.9f, 0f, 0f);

        // The HQ is so wide that every rocket hits it; the friend among them is spared.
        EntityId hq = SnaggletoothStage.Building(match, ShippedSnaggletooths.Hq, point.X, side: SideId.Orange);
        EntityId friend = SnaggletoothStage.Unit(match, ShippedSnaggletooths.Worker, point.X, 2.7f);
        int hp = match.GetUnit(friend).Hp;

        List<TickEvent> events = CastAndCollect(match, hero, AbilitySlot.FirstCombat, point);

        Assert.Equal(Enumerable.Repeat(_rockets.Damage, _rockets.Rockets), events.OfType<EntityDamaged>().Where(hit => hit.Target == hq).Select(hit => hit.Amount));
        Assert.Equal(hp, match.GetUnit(friend).Hp);
        Assert.All(events.OfType<AbilityBlast>(), blast => Assert.Equal((_rockets.BlastRadius, hero.Position), (blast.Radius, blast.From)));
    }

    [Fact]
    public void RocketsNeedAPointInReachOnKnownGroundAndTheirCooldown()
    {
        (Match match, UnitState hero) = With();
        Assert.Equal(OrderRejection.OutOfCastRange, TestHeroes.Cast(match, hero.Id, AbilitySlot.FirstCombat, new Vector3(_shoulders.CastRange + 0.5f, 0f, 0f)).Rejection);
        TestHeroes.MustCast(match, hero.Id, AbilitySlot.FirstCombat, new Vector3(5f, 0f, 0f));
        TestHeroes.RunSeconds(match, _shoulders.CooldownSeconds - 0.5f);
        Assert.Equal(OrderRejection.AbilityNotReady, TestHeroes.Cast(match, hero.Id, AbilitySlot.FirstCombat, new Vector3(5f, 0f, 0f)).Rejection);
        TestHeroes.RunSeconds(match, 0.6f);
        TestHeroes.MustCast(match, hero.Id, AbilitySlot.FirstCombat, new Vector3(5f, 0f, 0f));
    }

    [Fact]
    public void MagpieRollsTheScrapNearHimTowardHim()
    {
        (Match match, UnitState hero) = With();
        PileMagnet magpie = ShippedDefinitions.Effect<PileMagnet>(ShippedHeroes.Grizzik);
        Vector3 outside = new(0f, 0f, magpie.Radius + 0.5f);
        EntityId near = match.AddPile(ShippedGoods.Scrap, new Vector3(magpie.Radius - 0.1f, 0f, 0f), 5, 120f);
        EntityId far = match.AddPile(ShippedGoods.Scrap, outside, 5, 120f);

        TestHeroes.RunSeconds(match, 1f);
        Assert.Equal(magpie.Radius - 0.1f - magpie.Speed, PileAt(match, near).X, 0.05f);
        Assert.Equal(outside, PileAt(match, far));

        TestHeroes.RunSeconds(match, (magpie.Radius / magpie.Speed) - 1f);
        Assert.False(match.TryGetPile(near, out _));
        Assert.Equal(5 * _bolted.ArmourPerGood, hero.Conditions.Armour);
    }

    [Fact]
    public void ARollingPileStopsAtABuildingAndAWorkerGoesAfterIt()
    {
        (Match match, UnitState hero) = With();
        SnaggletoothStage.Building(match, ShippedSnaggletooths.Hovel, 4.5f);
        EntityId pile = match.AddPile(ShippedGoods.Scrap, new Vector3(7.8f, 0f, 0f), 40, 120f);
        EntityId worker = SnaggletoothStage.Unit(match, ShippedSnaggletooths.Worker, 7.8f, 9f);
        Assert.True(TestOrders.For(match, MatchOrderKind.GatherPile, [worker], pile).Succeeded);

        TestHeroes.RunSeconds(match, 3f);

        Assert.InRange(PileAt(match, pile).X, 5.5f, 7f);
        Assert.Equal(0, hero.Conditions.Armour);
        Assert.True(TestMatches.RunUntil(match, () => PileAmount(match, pile) < 40, 15f), "The Worker never reached the pile that rolled away.");
    }

    [Fact]
    public void KickItCranksHisSidesBuildingsForAWhileWithoutWearingThemDown()
    {
        (Match match, UnitState hero) = With();
        EntityId near = SnaggletoothStage.Building(match, ShippedSnaggletooths.ScrapWorkshop, 6f);
        EntityId far = SnaggletoothStage.Building(match, ShippedSnaggletooths.ScrapWorkshop, -16f);
        EntityId enemy = SnaggletoothStage.Building(match, ShippedSnaggletooths.Hovel, 0f, 8f, SideId.Orange);
        int hp = match.GetBuilding(near).Hp;

        TestHeroes.MustCast(match, hero.Id, AbilitySlot.Support);

        Assert.True(match.GetBuilding(near).RunsCranked);
        Assert.False(match.GetBuilding(near).IsCranked);
        Assert.False(match.GetBuilding(far).RunsCranked);
        Assert.False(match.GetBuilding(enemy).RunsCranked);
        TestHeroes.RunSeconds(match, _kickSeconds - 0.2f);
        Assert.True(match.GetBuilding(near).RunsCranked);
        TestHeroes.RunSeconds(match, 0.3f);
        Assert.False(match.GetBuilding(near).RunsCranked);
        Assert.Equal(hp, match.GetBuilding(near).Hp);
    }

    [Fact]
    public void AKickedBuildingThatItsPlayerCrankedStopsWearingDownForAsLong()
    {
        (Match match, UnitState hero) = With();
        EntityId hovel = SnaggletoothStage.Building(match, ShippedSnaggletooths.Hovel, 5f);
        Assert.True(TestOrders.OnBuilding(match, MatchOrderKind.SetCranked, hovel, 1).Succeeded);
        TestHeroes.MustCast(match, hero.Id, AbilitySlot.Support);
        int hp = match.GetBuilding(hovel).Hp;

        TestHeroes.RunSeconds(match, _kickSeconds - 0.2f);
        Assert.Equal(hp, match.GetBuilding(hovel).Hp);
        TestHeroes.RunSeconds(match, 3f);
        float worn = 2.8f * ShippedDefinitions.Building(ShippedSnaggletooths.Hovel).Crank!.HpShareLostPerSecond * match.GetBuilding(hovel).MaxHp;
        Assert.Equal(hp - worn, match.GetBuilding(hovel).Hp, 2f);
        Assert.True(match.GetBuilding(hovel).IsCranked);
    }

    [Fact]
    public void AKickedHovelBringsPeopleFaster()
    {
        (Match match, UnitState hero) = With();
        SnaggletoothStage.Building(match, ShippedSnaggletooths.Hovel, 5f);
        TestHeroes.MustCast(match, hero.Id, AbilitySlot.Support);

        // The second is there once both the Hovel's and the HQ's own, which has no Crank, have come.
        BuildingRecord record = ShippedDefinitions.Building(ShippedSnaggletooths.Hovel);
        float hovel = record.Arrivals!.Seconds - (_kickSeconds * (record.Crank!.WorkFactor - 1f));
        float expected = System.Math.Max(hovel, ShippedDefinitions.Building(ShippedSnaggletooths.Hq).Arrivals!.Seconds);
        Assert.Equal(expected, SnaggletoothStage.SecondsUntil(match, () => SnaggletoothStage.Count(match, ShippedSnaggletooths.Worker) == 2, expected + 15f), 0.3f);
    }

    [Fact]
    public void AKickedBuildingShotDownExplodes()
    {
        (Match match, UnitState hero) = With();
        EntityId hovel = SnaggletoothStage.Building(match, ShippedSnaggletooths.Hovel, 5f);
        EntityId bystander = SnaggletoothStage.Unit(match, ShippedSnaggletooths.Worker, 5f, 3.5f);
        TestHeroes.MustCast(match, hero.Id, AbilitySlot.Support);

        TestDamage.Deal(match, hovel, match.GetBuilding(hovel).Hp);

        Assert.True(!match.TryGetUnit(bystander, out UnitState? hurt) || hurt.Hp < hurt.MaxHp);
    }

    [Fact]
    public void KickItNeedsABuildingWithACrankNearHim()
    {
        (Match match, UnitState hero) = With();
        SnaggletoothStage.Building(match, ShippedSnaggletooths.Hq, 6f);
        Assert.Equal(OrderRejection.NothingToAffect, TestHeroes.Cast(match, hero.Id, AbilitySlot.Support).Rejection);
        Assert.Equal(0f, hero.Hero!.CooldownOf(AbilitySlot.Support));

        SnaggletoothStage.Building(match, ShippedSnaggletooths.Hovel, 0f, 6f);
        TestHeroes.MustCast(match, hero.Id, AbilitySlot.Support);
        Assert.Equal(OrderRejection.AbilityNotReady, TestHeroes.Cast(match, hero.Id, AbilitySlot.Support).Rejection);
    }

    private static (Match Match, UnitState Hero) With()
    {
        Match match = SnaggletoothStage.OnFlatGround();
        return (match, match.GetUnit(SnaggletoothStage.Unit(match, ShippedHeroes.Grizzik, 0f)));
    }

    private static Vector3 PileAt(Match match, EntityId pile) => match.TryGetPile(pile, out GroundPile? found) ? found.Position : default;

    private static int PileAmount(Match match, EntityId pile) => match.TryGetPile(pile, out GroundPile? found) ? found.Amount : 0;

    private static List<AbilityBlast> Volley(Match match, UnitState hero, Vector3 point)
    {
        List<AbilityBlast> rockets = [.. CastAndCollect(match, hero, AbilitySlot.FirstCombat, point).OfType<AbilityBlast>()];
        Assert.All(rockets, rocket => Assert.InRange(Vector3.Distance(rocket.Position, point), 0f, _rockets.SpreadRadius + 0.01f));
        return rockets;
    }

    private static List<TickEvent> CastAndCollect(Match match, UnitState hero, AbilitySlot slot, Vector3 point)
    {
        match.Submit(hero.Side, MatchOrder.CastAbility(hero.Side, hero.Id, slot, point, default));
        return SnaggletoothStage.Events(match, 0.05f);
    }
}
