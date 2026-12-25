using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using NexusClash.Simulation.Buildings;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Goods;
using NexusClash.Simulation.MapGeneration;
using NexusClash.Simulation.Matches;
using NexusClash.Simulation.Net;
using NexusClash.Simulation.Orders;
using NexusClash.Simulation.Tests.Shared;
using NexusClash.Simulation.Units;
using NexusClash.Simulation.Views;
using Xunit;

namespace NexusClash.Simulation.Tests.Heroes;

/// <summary>How Captain Jackdaw Finch fights and steals, on the definitions the game ships. What he does to buildings is in <see cref="JackdawBreakingTests"/>.</summary>
public sealed class JackdawAbilityTests
{
    private const AbilitySlot Grapple = AbilitySlot.FirstCombat;
    private const AbilitySlot Flurry = AbilitySlot.SecondCombat;

    private static readonly UnitRecord _jackdaw = ShippedDefinitions.Unit(ShippedHeroes.JackdawFinch);
    private static readonly Riposte _riposte = ShippedDefinitions.Effect<Riposte>(ShippedHeroes.JackdawFinch);
    private static readonly SwingToEdge _swing = ShippedDefinitions.Effect<SwingToEdge>(ShippedHeroes.JackdawFinch);
    private static readonly BladeFlurry _flurry = ShippedDefinitions.Effect<BladeFlurry>(ShippedHeroes.JackdawFinch);
    private static readonly StealOnHit _steal = ShippedDefinitions.Effect<StealOnHit>(ShippedHeroes.JackdawFinch);

    [Fact]
    public void AfterAQuietTimeTheFirstHitDoesNothingAndIsPaidBackAtOnce()
    {
        Match match = TestHeroes.Match(ShippedBlackquill.Id, ShippedBlackquill.Id);

        // Cyan's Units act first, so the attacker is the one to strike first.
        EntityId attacker = Spawn(match, ShippedBlackquill.Hookblade, 1f, 0f).Id;
        UnitState jackdaw = Spawn(match, ShippedHeroes.JackdawFinch, 0f, 0f, SideId.Orange);
        Assert.True(IsOnGuard(match, jackdaw));
        match.Submit(SideId.Cyan, MatchOrder.ForUnits(MatchOrderKind.Attack, SideId.Cyan, [attacker], jackdaw.Id));
        List<TickEvent> events = [.. ScenarioKeyframes.Step(match).Events];

        Assert.Equal(_jackdaw.MaxHp, jackdaw.Hp);
        int back = (int)(_jackdaw.Weapon!.Damage * _riposte.DamageFactor);
        Assert.Equal(back, events.OfType<EntityDamaged>().First(hit => hit.Target == attacker).Amount);
        AbilityCast shown = Assert.Single(Told(match, SideId.Cyan, events).OfType<AbilityCast>());
        Assert.Equal((new DefinitionId("riposte"), attacker), (shown.Ability, shown.Target));
        Assert.False(IsOnGuard(match, jackdaw));

        Assert.True(TestMatches.RunUntil(match, () => jackdaw.Hp < _jackdaw.MaxHp, 2f));
    }

    [Fact]
    public void AFarAttackerIsNotHitBackAndEveryHitStartsTheQuietTimeAnew()
    {
        Match match = TestHeroes.Match(ShippedBlackquill.Id);
        UnitState jackdaw = Jackdaw(match);

        TestDamage.Deal(match, jackdaw.Id, 1, new Vector3(5f, 0f, 0f));
        Assert.Equal(_jackdaw.MaxHp, jackdaw.Hp);
        TestDamage.Deal(match, jackdaw.Id, 1, new Vector3(5f, 0f, 0f));
        Assert.Equal(_jackdaw.MaxHp - 1, jackdaw.Hp);

        TestHeroes.RunSeconds(match, _riposte.QuietSeconds - 0.5f);
        Assert.False(IsOnGuard(match, jackdaw));
        Assert.True(Observer.Observe(match, Viewer.Of(jackdaw.Side)).TryGetUnit(jackdaw.Id, out UnitView own));
        Assert.InRange(own.Detail!.Hero!.CooldownOf(AbilitySlot.CombatPassive), 0.4f, 0.6f);
        TestHeroes.RunSeconds(match, 0.7f);
        Assert.True(IsOnGuard(match, jackdaw));

        // His own hit is a fight too.
        EntityId station = match.AddBuilding(SideId.Orange, TestMatches.Station, jackdaw.Position + new Vector3(3f, 0f, 0f));
        Assert.True(TestOrders.For(match, MatchOrderKind.Attack, [jackdaw.Id], station).Succeeded);
        Assert.True(TestMatches.RunUntil(match, () => match.GetBuilding(station).IsDamaged, 3f));
        Assert.False(IsOnGuard(match, jackdaw));
    }

    [Fact]
    public void HeSwingsOverACliffToABuildingAndKicksWhoeverHePassesOnce()
    {
        Match match = OnCliff();
        UnitState jackdaw = Jackdaw(match, -5f);
        EntityId station = match.AddBuilding(SideId.Orange, TestMatches.Station, new Vector3(5f, 0f, 0f));
        UnitState passed = Spawn(match, TestHeroes.OrangeWorker, -2f, 0.6f, SideId.Orange);
        UnitState aside = Spawn(match, TestHeroes.OrangeWorker, -2f, 3f, SideId.Orange);
        UnitState own = Spawn(match, ShippedBlackquill.Worker, -3f, -0.6f);
        (Vector3 before, Vector3 middle) = (passed.Position, match.GetBuilding(station).Position);

        TestHeroes.MustCast(match, jackdaw.Id, Grapple, middle);
        Assert.True(TestMatches.RunUntil(match, () => jackdaw.CanAct, 2f));
        Assert.InRange(Match.DistanceToEdge(match.GetBuilding(station), jackdaw.Position), 0f, 1.5f);
        TestHeroes.RunSeconds(match, 0.5f);

        Assert.Equal(passed.MaxHp - _swing.Damage, passed.Hp);
        Assert.InRange(Vector3.Distance(before, passed.Position), _swing.PushMetres * 0.8f, _swing.PushMetres * 1.1f);
        Assert.Equal((aside.MaxHp, own.MaxHp), (aside.Hp, own.Hp));
    }

    [Fact]
    public void HeSwingsUpToACliffEdgeButNotToBareGround()
    {
        Match match = OnCliff();
        UnitState jackdaw = Jackdaw(match, -5f);

        Assert.Equal(OrderRejection.NothingToSwingTo, TestHeroes.Cast(match, jackdaw.Id, Grapple, new Vector3(-9f, 0f, 0f)).Rejection);
        Assert.Equal(OrderRejection.OutOfCastRange, TestHeroes.Cast(match, jackdaw.Id, Grapple, new Vector3(0.6f, 0f, 14f)).Rejection);
        TestHeroes.MustCast(match, jackdaw.Id, Grapple, new Vector3(0.6f, 0f, 0f));
        Assert.True(TestMatches.RunUntil(match, () => jackdaw.CanAct, 2f));

        Assert.InRange(jackdaw.Position.X, 0f, 2f);
        Assert.Equal(OrderRejection.AbilityNotReady, TestHeroes.Cast(match, jackdaw.Id, Grapple, new Vector3(-0.6f, 0f, 0f)).Rejection);
    }

    [Fact]
    public void ABuildingTheFogHidesIsRefusedLikeBareGround()
    {
        Match match = TestHeroes.Match(ShippedBlackquill.Id, fogOfWar: true);
        Vector3 at = new(11f, 0f, 0f);
        UnitState jackdaw = Jackdaw(match, 4f);
        TestHeroes.RunSeconds(match, 0.2f); // His Side has seen this ground now.
        TestOrders.WalkTo(match, jackdaw.Id, new Vector3(-8f, 0f, 0f));
        EntityId station = match.AddBuilding(SideId.Orange, TestMatches.Station, at);
        TestOrders.WalkTo(match, jackdaw.Id, new Vector3(-2.5f, 0f, 0f));

        // Out of his sight from here, with its near edge still in range of the rope for whoever knew of it.
        Vector3 edge = Match.ClosestEdgePoint(match.GetBuilding(station).Position, match.GetBuilding(station).Footprint, jackdaw.Position);
        Assert.False(match.Fog.IsVisibleTo(SideId.Cyan, station), "He sees it from here.");
        Assert.Equal(OrderRejection.NothingToSwingTo, TestHeroes.Cast(match, jackdaw.Id, Grapple, jackdaw.Position + (Vector3.Normalize(edge - jackdaw.Position) * 11.9f)).Rejection);
    }

    [Fact]
    public void TheFlurryHitsAllAroundHimThenTheWeakestAgain()
    {
        Match match = TestHeroes.Match(ShippedBlackquill.Id);
        UnitState jackdaw = Jackdaw(match);
        Assert.Equal(OrderRejection.NothingToAffect, TestHeroes.Cast(match, jackdaw.Id, Flurry).Rejection);
        UnitState strong = Spawn(match, TestHeroes.OrangeWorker, 2f, 0f, SideId.Orange);
        UnitState weak = Spawn(match, TestHeroes.OrangeWorker, 0f, 2f, SideId.Orange);
        UnitState far = Spawn(match, TestHeroes.OrangeWorker, 0f, -5f, SideId.Orange);
        TestDamage.Deal(match, weak.Id, 5, new Vector3(0f, 0f, 7f), SideId.Cyan);

        TestHeroes.MustCast(match, jackdaw.Id, Flurry);

        Assert.Equal(strong.MaxHp - _flurry.Damage, strong.Hp);
        Assert.Equal(System.Math.Max(0, weak.MaxHp - 5 - _flurry.Damage - _flurry.WeakestDamage), weak.Hp);
        Assert.Equal(far.MaxHp, far.Hp);
    }

    [Fact]
    public void EachHitTakesOfWhatTheVictimHasMostAsShiniesWhenTheCrowsHaveNoUseForIt()
    {
        Match match = TestHeroes.Match(ShippedBlackquill.Id);
        UnitState jackdaw = Jackdaw(match);
        TestMatches.SetGoods(match, SideId.Cyan, []);
        TestMatches.SetGoods(match, SideId.Orange, ShippedGoods.Of(wood: 5, ammo: 9));
        EntityId station = match.AddBuilding(SideId.Orange, TestMatches.Station, new Vector3(3f, 0f, 0f));
        match.Submit(SideId.Cyan, MatchOrder.ForUnits(MatchOrderKind.Attack, SideId.Cyan, [jackdaw.Id], station));

        List<TickEvent> events = [];
        RunUntilHits(match, events, 3);

        Assert.Equal([new GoodAmount(new DefinitionId("shinies"), 3 * _steal.Amount)], TestMatches.GoodsOf(match, SideId.Cyan));
        Assert.Equal(ShippedGoods.Of(wood: 5, ammo: 9 - (3 * _steal.Amount)), TestMatches.GoodsOf(match, SideId.Orange));
        Assert.Equal(3, Told(match, SideId.Orange, events).OfType<GoodsStolen>().Count(theft => theft.From == station));
        Assert.Empty(Told(match, SideId.Cyan, events).OfType<GoodsStolen>());

        TestMatches.SetGoods(match, SideId.Orange, []);
        events.Clear();
        RunUntilHits(match, events, 1);
        Assert.Empty(events.OfType<GoodsStolen>());
    }

    /// <summary>Runs until <paramref name="hits"/> hits landed, and adds what happened to <paramref name="events"/>.</summary>
    private static void RunUntilHits(Match match, List<TickEvent> events, int hits)
    {
        for (int tick = 0; events.OfType<EntityDamaged>().Count() < hits; tick++)
        {
            Assert.True(tick < 10 * TickRate.TicksPerSecond, "He doesn't hit.");
            events.AddRange(ScenarioKeyframes.Step(match).Events);
        }
    }

    /// <summary>What <paramref name="side"/> is told of <paramref name="events"/>, as a Guest gets it.</summary>
    private static IReadOnlyList<TickEvent> Told(Match match, SideId side, IReadOnlyList<TickEvent> events)
    {
        MatchView view = Observer.Observe(match, Viewer.Of(side));
        return MatchSnapshot.Decode(MatchSnapshot.Encode(view, [.. Observer.FilterEvents(events, null, view)])).Events;
    }

    private static bool IsOnGuard(Match match, UnitState jackdaw)
    {
        Assert.True(Observer.Observe(match, Viewer.Of(SideId.Orange)).TryGetUnit(jackdaw.Id, out UnitView view));
        return view.Conditions.HasFlag(UnitConditionFlags.OnGuard);
    }

    private static UnitState Jackdaw(Match match, float x = 0f) => Spawn(match, ShippedHeroes.JackdawFinch, x, 0f);

    private static UnitState Spawn(Match match, DefinitionId unit, float x, float z, SideId side = SideId.Cyan) =>
        match.GetUnit(match.SpawnUnit(side, unit, new Vector3(x, 0f, z)));

    /// <summary>The Blackquill against the Clankers on a Map whose east half is a level higher, with no way up.</summary>
    private static Match OnCliff()
    {
        GeneratedMap map = TestElevationMaps.TwoLevelMap(withRamp: false);
        MatchStartSettings settings = new(MatchFormat.OneVsOne, 7) { Map = map, FogOfWar = false, Factions = [ShippedBlackquill.Id, TestHeroes.Clankers] };
        return new Match(settings, ShippedDefinitions.For(settings.Factions), TestMaps.Pathfinder(map.Terrain));
    }
}
