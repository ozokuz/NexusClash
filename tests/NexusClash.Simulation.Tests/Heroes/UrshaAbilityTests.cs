using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using NexusClash.Simulation.Combat;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Matches;
using NexusClash.Simulation.Orders;
using NexusClash.Simulation.Tests.Factions;
using NexusClash.Simulation.Tests.Shared;
using Xunit;

namespace NexusClash.Simulation.Tests.Heroes;

/// <summary>What Warmother Ursha does in a fight, on the definitions the game ships.</summary>
public sealed class UrshaAbilityTests
{
    private static OrderRejection Challenge(Match match, EntityId hero, EntityId target) => TestHeroes.Cast(match, hero, AbilitySlot.FirstCombat, target: target).Rejection;

    private static bool Attack(Match match, EntityId unit, EntityId target, OrderRejection refusal = OrderRejection.None)
    {
        SideId side = match.GetUnit(unit).Side;
        OrderOutcome outcome = TestOrders.Submit(match, MatchOrderKind.Attack, side, [unit], target);
        Assert.Equal(refusal, outcome.Rejection);
        return outcome.Succeeded;
    }

    [Theory]
    [InlineData("cleaver")]
    [InlineData("orc_worker")]
    [InlineData("warmother_ursha")]
    public void WitnessMePaysForEachEnemySheDefeatsHerself(string victim)
    {
        DefeatReward reward = ShippedDefinitions.Effect<DefeatReward>(ShippedHeroes.Ursha);
        int glory = victim switch { "cleaver" => reward.ForCombatUnit, "orc_worker" => reward.ForOtherUnit, _ => reward.ForHero };
        Match match = GorrakaiStage.OnFlatGround();
        EntityId enemy = GorrakaiStage.Unit(match, new DefinitionId(victim), 1.5f, side: SideId.Orange);
        TestDamage.Deal(match, enemy, match.GetUnit(enemy).Hp - 1);
        EntityId hero = GorrakaiStage.Unit(match, ShippedHeroes.Ursha, 0f);

        Attack(match, hero, enemy);
        GorrakaiStage.SecondsUntil(match, () => !match.TryGetUnit(enemy, out _), 5f);

        Assert.Equal(glory, GorrakaiStage.Goods(match).Glory);
    }

    [Fact]
    public void WitnessMePaysNothingForWhatSomeoneElseDefeats()
    {
        Match match = GorrakaiStage.OnFlatGround();
        EntityId hero = GorrakaiStage.Unit(match, ShippedHeroes.Ursha, 0f);
        EntityId enemy = GorrakaiStage.Unit(match, ShippedGorrakai.Cleaver, 1.5f, side: SideId.Orange);
        Attack(match, hero, enemy);
        GorrakaiStage.SecondsUntil(match, () => match.GetUnit(enemy).Hp < match.GetUnit(enemy).MaxHp, 3f);

        TestDamage.Destroy(match, enemy);

        Assert.Equal(0, GorrakaiStage.Goods(match).Glory);
    }

    [Fact]
    public void AChallengeLetsTheTwoAttackOnlyEachOtherWhileOthersMayJoinIn()
    {
        Match match = GorrakaiStage.OnFlatGround();
        EntityId hero = GorrakaiStage.Unit(match, ShippedHeroes.Ursha, 0f);
        EntityId friend = GorrakaiStage.Unit(match, ShippedGorrakai.Cleaver, 5f, 2f);
        EntityId rival = GorrakaiStage.Unit(match, ShippedGorrakai.Cleaver, 5f, side: SideId.Orange);
        EntityId other = GorrakaiStage.Unit(match, ShippedGorrakai.Drummer, -1.5f, side: SideId.Orange);
        Attack(match, hero, other);
        Attack(match, rival, friend);

        Assert.Equal(OrderRejection.None, Challenge(match, hero, rival));
        Attack(match, hero, other, OrderRejection.Challenged);
        Attack(match, rival, friend, OrderRejection.Challenged);
        Attack(match, friend, rival);
        List<EntityDamaged> hits = [.. GorrakaiStage.Events(match, ShippedDefinitions.Effect<ChallengeUnit>(ShippedHeroes.Ursha).Seconds - 0.5f).OfType<EntityDamaged>()];

        Assert.Contains(hits, hit => hit.Target == rival && hit.Source == friend);
        Assert.Contains(hits, hit => hit.Target == hero && hit.Source == rival);
        Assert.All(hits.Where(hit => hit.Source == hero), hit => Assert.Equal(rival, hit.Target));
        Assert.All(hits.Where(hit => hit.Source == rival), hit => Assert.Equal(hero, hit.Target));

        GorrakaiStage.Seconds(match, 0.6f); // Its time is over.
        Attack(match, hero, other);
    }

    [Fact]
    public void AChallengeEndsWhenOneOfTheTwoDies()
    {
        Match match = GorrakaiStage.OnFlatGround();
        EntityId hero = GorrakaiStage.Unit(match, ShippedHeroes.Ursha, 0f);
        EntityId rival = GorrakaiStage.Unit(match, ShippedGorrakai.Drummer, 5f, side: SideId.Orange);
        EntityId other = GorrakaiStage.Unit(match, ShippedGorrakai.Drummer, -1.5f, side: SideId.Orange);
        Challenge(match, hero, rival);
        Attack(match, hero, other, OrderRejection.Challenged);

        TestDamage.Destroy(match, rival);

        Attack(match, hero, other);
    }

    [Fact]
    public void AChallengeEndsWhenOneOfTheTwoGoesInside()
    {
        Match match = GorrakaiStage.OnFlatGround();
        EntityId hero = GorrakaiStage.Unit(match, ShippedHeroes.Ursha, 0f);
        EntityId ring = GorrakaiStage.Building(match, ShippedGorrakai.FightingRing, 9f, side: SideId.Orange);
        EntityId rival = GorrakaiStage.Unit(match, ShippedGorrakai.Worker, 5.8f, side: SideId.Orange);
        EntityId other = GorrakaiStage.Unit(match, ShippedGorrakai.Drummer, -1.5f, side: SideId.Orange);
        TestMatches.SetGoods(match, SideId.Orange, ShippedGoods.Of(wood: 100, ore: 100));
        Challenge(match, hero, rival);
        Attack(match, hero, other, OrderRejection.Challenged);

        Assert.True(TestMatches.Order(match, SideId.Orange, MatchOrder.Retrain(SideId.Orange, [rival], ring, ShippedGorrakai.Cleaver)).Succeeded);
        GorrakaiStage.SecondsUntil(match, () => match.UnitsInside.Count == 1, 3f);

        Attack(match, hero, other);
    }

    [Fact]
    public void AChallengeNeedsAnEnemyUnitInReach()
    {
        Match match = GorrakaiStage.OnFlatGround();
        EntityId hero = GorrakaiStage.Unit(match, ShippedHeroes.Ursha, 0f);
        EntityId own = GorrakaiStage.Unit(match, ShippedGorrakai.Worker, 2f);
        EntityId far = GorrakaiStage.Unit(match, ShippedGorrakai.Worker, 0f, 9f, SideId.Orange);
        EntityId near = GorrakaiStage.Unit(match, ShippedGorrakai.Worker, 0f, 4f, SideId.Orange);
        EntityId building = GorrakaiStage.Building(match, ShippedGorrakai.MootStone, -4f, side: SideId.Orange);

        Assert.Equal(OrderRejection.FriendlyTarget, Challenge(match, hero, own));
        Assert.Equal(OrderRejection.InvalidTarget, Challenge(match, hero, building));
        Assert.Equal(OrderRejection.OutOfCastRange, Challenge(match, hero, far));
        Assert.Equal(OrderRejection.None, Challenge(match, hero, near));
        Assert.Equal(OrderRejection.AbilityNotReady, Challenge(match, hero, near));
    }

    [Fact]
    public void BloodroarKeepsOrcsNearHerAliveForAWhile()
    {
        Match match = GorrakaiStage.OnFlatGround();
        EntityId hero = GorrakaiStage.Unit(match, ShippedHeroes.Ursha, 0f);
        EntityId near = GorrakaiStage.Unit(match, ShippedGorrakai.Cleaver, 6f);
        EntityId far = GorrakaiStage.Unit(match, ShippedGorrakai.Worker, -8f);
        TestHeroes.MustCast(match, hero, AbilitySlot.SecondCombat);

        foreach (EntityId target in new[] { hero, near, far })
        {
            TestDamage.QueueDestroy(match, target);
        }

        TestMatches.RunTicks(match, 1);
        Assert.Equal((1, 1), (match.GetUnit(hero).Hp, match.GetUnit(near).Hp));
        Assert.False(match.TryGetUnit(far, out _));

        GorrakaiStage.Seconds(match, ShippedDefinitions.Effect<AffectUnits>(ShippedHeroes.Ursha).Conditions.Single().Seconds);
        TestDamage.Destroy(match, near);
    }
}
