using System;
using System.Linq;
using System.Numerics;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Matches;
using NexusClash.Simulation.Orders;
using NexusClash.Simulation.Tests.Shared;
using NexusClash.Simulation.Units;
using Xunit;

namespace NexusClash.Simulation.Tests.Hoards;

/// <summary>What a Side's unspent Goods do to the damage its Units deal and take, and how that follows the Stockpile.</summary>
public sealed class HoardTests
{
    private const SideId Cyan = SideId.Cyan;
    private const SideId Orange = SideId.Orange;

    private static (EntityId Own, EntityId Enemy) StartDuel(Match match)
    {
        EntityId own = match.SpawnUnit(Cyan, TestHoarders.Digger, Vector3.Zero);
        EntityId enemy = match.SpawnUnit(Orange, TestHoarders.Digger, new Vector3(1f, 0f, 0f));
        TestHoarders.Duel(match, own, enemy);
        return (own, enemy);
    }

    [Theory]
    [InlineData(39, 0, 0, 100, 100)]
    [InlineData(40, 0, 0, 105, 96)]
    [InlineData(0, 13, 0, 100, 100)] // 39
    [InlineData(1, 6, 7, 105, 96)] // 1 + 18 + 21
    [InlineData(79, 0, 0, 105, 96)]
    [InlineData(80, 0, 0, 110, 92)]
    [InlineData(120, 0, 0, 115, 88)]
    [InlineData(160, 0, 0, 120, 84)]
    [InlineData(200, 0, 0, 125, 80)]
    [InlineData(239, 0, 0, 125, 80)]
    [InlineData(240, 0, 0, 130, 76)]
    [InlineData(5000, 0, 0, 130, 76)]
    public void EveryFullFortyIsALevelUpToSix(int wood, int metal, int crystal, int dealt, int taken)
    {
        Match match = TestHoarders.OnFlatGround();
        TestMatches.SetGoods(match, Cyan, ShippedGoods.Of(wood: wood, metal: metal, crystal: crystal));
        (EntityId own, EntityId enemy) = StartDuel(match);

        Assert.Equal((dealt, taken), TestHoarders.NextHits(match, own, enemy));
    }

    [Fact]
    public void APurchaseInAFightCostsItsLevelAndTheRefundBringsItBack()
    {
        Match match = TestHoarders.OnFlatGround();
        TestMatches.SetGoods(match, Cyan, ShippedGoods.Of(wood: 45));
        (EntityId own, EntityId enemy) = StartDuel(match);
        Assert.Equal((105, 96), TestHoarders.NextHits(match, own, enemy));

        Assert.True(TestMatches.Place(match, Cyan, TestMatches.Shed, new Vector3(-8f, 0f, 10f)).Succeeded);
        Assert.Equal((100, 100), TestHoarders.NextHits(match, own, enemy));

        EntityId site = match.Buildings.Single(building => building.Definition == TestMatches.Shed).Id;
        Assert.True(TestOrders.OnBuilding(match, MatchOrderKind.Deconstruct, site).Succeeded);
        Assert.Equal((105, 96), TestHoarders.NextHits(match, own, enemy));
    }

    [Fact]
    public void StolenGoodsMoveTheLevelToTheThief()
    {
        Match match = TestHoarders.OnFlatGround(isMirror: true);
        TestMatches.SetGoods(match, Cyan, ShippedGoods.Of(wood: 40));
        TestMatches.SetGoods(match, Orange, []);
        (EntityId own, EntityId enemy) = StartDuel(match);
        Assert.Equal((105, 96), TestHoarders.NextHits(match, own, enemy));

        TestHoarders.Steal(match, Cyan, Orange, ShippedGoods.Wood, 1);
        Assert.Equal((100, 100), TestHoarders.NextHits(match, own, enemy));
        TestHoarders.Steal(match, Cyan, Orange, ShippedGoods.Wood, 39);
        Assert.Equal((96, 105), TestHoarders.NextHits(match, own, enemy));
    }

    /// <summary>10 × 1.05 × 0.96 is 10.08. Rounded after each Side's part it would be 11.</summary>
    [Fact]
    public void BothSidesHoardsAreRoundedOnce()
    {
        Match match = TestHoarders.OnFlatGround(isMirror: true, diggerDamage: 10);
        TestMatches.SetGoods(match, Cyan, ShippedGoods.Of(wood: 40));
        TestMatches.SetGoods(match, Orange, ShippedGoods.Of(wood: 40));
        (EntityId own, EntityId enemy) = StartDuel(match);

        Assert.Equal((10, 10), TestHoarders.NextHits(match, own, enemy));
    }

    [Fact]
    public void ItDoesNothingForBuildings()
    {
        Match match = TestHoarders.OnFlatGround();
        TestMatches.SetGoods(match, Cyan, ShippedGoods.Of(wood: 240, ammo: 10));
        EntityId turret = match.AddBuilding(Cyan, TestMatches.Turret, new Vector3(0f, 0f, 3f));
        EntityId enemy = match.SpawnUnit(Orange, TestHoarders.Digger, Vector3.Zero);
        TestHoarders.Attack(match, enemy, turret);

        (int dealt, int taken) = TestHoarders.NextHits(match, enemy, turret);
        Assert.Equal((100, match.Definitions.GetBuilding(TestMatches.Turret).WeaponDamage), (dealt, taken));
    }

    [Fact]
    public void AHerosStormCarriesItEvenOnceTheHeroIsGone()
    {
        MatchDefinitions shipped = ShippedDefinitions.Create();
        MatchDefinitions definitions = shipped.With(factions: [.. shipped.Factions.Select(faction => faction with { Hoard = TestHoarders.Rule })]);
        Match match = TestHeroes.Match(ShippedElarans.Id, definitions: definitions);
        TestMatches.SetGoods(match, Cyan, ShippedGoods.Of(wood: 240));
        TestMatches.SetGoods(match, Orange, []);
        EntityId hero = match.SpawnUnit(Cyan, ShippedHeroes.Ysolde, Vector3.Zero);
        EntityId target = match.AddBuilding(Orange, ShippedElarans.House, new Vector3(0f, 0f, 10f));
        TestHeroes.MustCast(match, hero, AbilitySlot.SecondCombat, new Vector3(0f, 0f, 10f));
        TestHeroes.Kill(match, hero);
        int before = match.GetBuilding(target).Hp;
        DamageStorm storm = ShippedDefinitions.Effect<DamageStorm>(ShippedHeroes.Ysolde);

        TestHeroes.RunSeconds(match, storm.PulseSeconds);

        Assert.False(match.TryGetUnit(hero, out _));
        Assert.Equal((int)MathF.Round(storm.Damage * 1.3f), before - match.GetBuilding(target).Hp);
    }

    [Fact]
    public void SenselessHoardsAreRefused()
    {
        Refused(rule => rule with { WeightPerLevel = 0 });
        Refused(rule => rule with { MaxLevel = 0 });
        Refused(rule => rule with { DamagePerLevel = -0.1f });
        Refused(rule => rule with { ProtectionPerLevel = 0.2f });

        static void Refused(Func<HoardRecord, HoardRecord> change) =>
            Assert.Throws<ArgumentException>(() => TestHoarders.AddTo(TestMatches.Definitions(), rule: change(TestHoarders.Rule)));
    }
}
