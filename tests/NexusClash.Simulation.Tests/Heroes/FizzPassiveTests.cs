using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Matches;
using NexusClash.Simulation.Orders;
using NexusClash.Simulation.Tests.Factions;
using NexusClash.Simulation.Tests.Shared;
using Xunit;

namespace NexusClash.Simulation.Tests.Heroes;

/// <summary>What the buildings of Auntie Fizz's Side do when they are destroyed near her: Rigged and Tidy Bang.</summary>
public sealed class FizzPassiveTests
{
    private static readonly RiggedBuildings _rigged = ShippedDefinitions.Effect<RiggedBuildings>(ShippedHeroes.Fizz);
    private static readonly int _full = ShippedDefinitions.Unit(ShippedSnaggletooths.Worker).MaxHp;

    /// <summary>What a Scrap Workshop leaves where she is not near.</summary>
    private static readonly int _wreck = (int)(ShippedDefinitions.Building(ShippedSnaggletooths.ScrapWorkshop).Cost.Sum(good => good.Amount)
        * ShippedDefinitions.For(ShippedSnaggletooths.Id).Factions[0].Wreckage!.BuildingShare);

    // Far enough that a test attacker is outside the blast.
    private static readonly Vector3 _attackerAt = new(5f, 0f, -6.5f);

    [Fact]
    public void ABuildingDestroyedNearHerHurtsEnemiesCloseToIt()
    {
        Match match = With();
        EntityId hovel = SnaggletoothStage.Building(match, ShippedSnaggletooths.Hovel, 4.5f, 0.5f);
        float edge = 2f + _rigged.BlastRadius + ShippedDefinitions.Unit(ShippedSnaggletooths.Worker).Radius; // Its wall is at 2 m.
        EntityId close = Worker(match, 4.5f, edge - 0.15f, SideId.Orange);
        EntityId far = Worker(match, 4.5f, edge + 0.15f, SideId.Orange);
        EntityId own = Worker(match, 5f, -3f, SideId.Cyan);

        List<TickEvent> events = [.. TestDamage.Destroy(match, hovel, _attackerAt).Events];

        Assert.Equal((_full - _rigged.Damage, _full, _full), (HpOf(match, close), HpOf(match, far), HpOf(match, own)));
        AbilityBlast blast = Assert.Single(events.OfType<AbilityBlast>());
        Assert.Equal((SideId.Cyan, 1.5f + _rigged.BlastRadius), (blast.Side, blast.Radius)); // From the edge.
    }

    [Theory]
    [InlineData(-0.1f, true)]
    [InlineData(0.1f, false)]
    public void OnlyBuildingsNearHerAreRigged(float past, bool blowsUp)
    {
        float distance = 1.5f + _rigged.Radius + past; // 1.5 m of it is the building.
        Match match = With();
        EntityId hovel = SnaggletoothStage.Building(match, ShippedSnaggletooths.Hovel, 4.5f, 0.5f);
        match.GetUnit(HeroOf(match)).Position = new Vector3(4.5f - distance, 0f, 0f);
        EntityId enemy = Worker(match, 5f, 3f, SideId.Orange);

        TestDamage.Destroy(match, hovel, _attackerAt);

        Assert.Equal(blowsUp ? _full - _rigged.Damage : _full, HpOf(match, enemy));
    }

    [Fact]
    public void AConstructionSiteIsRiggedTooButAnEnemysBuildingIsNot()
    {
        Match match = With();
        EntityId site = match.AddBuilding(SideId.Cyan, ShippedSnaggletooths.Hovel, new Vector3(5f, 0f, 0f), underConstruction: true);
        EntityId enemy = Worker(match, 5f, 3f, SideId.Orange);
        TestDamage.Destroy(match, site, _attackerAt);
        Assert.Equal(_full - _rigged.Damage, HpOf(match, enemy));

        EntityId theirs = SnaggletoothStage.Building(match, ShippedSnaggletooths.Hovel, 5f, 0f, SideId.Orange);
        TickResult result = TestDamage.Destroy(match, theirs, _attackerAt);
        Assert.Empty(result.Events.OfType<AbilityBlast>());
    }

    [Fact]
    public void ACrankExplosionNearHerSparesHerOwnSideAndAddsToTheBlast()
    {
        Match match = With();
        EntityId hovel = SnaggletoothStage.Building(match, ShippedSnaggletooths.Hovel, 5f);
        EntityId own = Worker(match, 5f, -3f, SideId.Cyan);
        EntityId turret = SnaggletoothStage.Building(match, ShippedSnaggletooths.ScrapWorkshop, 5f, 5f, SideId.Orange);
        int hp = match.GetBuilding(turret).Hp;
        Assert.True(TestOrders.OnBuilding(match, MatchOrderKind.SetCranked, hovel, 1).Succeeded);

        TickResult result = TestDamage.Destroy(match, hovel, _attackerAt);

        Assert.Single(result.Events.OfType<BuildingExploded>());
        Assert.Equal(_full, HpOf(match, own));
        Assert.Equal(hp - CrankBlast - _rigged.Damage, match.GetBuilding(turret).Hp);
    }

    [Fact]
    public void ACrankExplosionFarFromHerHurtsEveryoneStill()
    {
        Match match = With();
        match.GetUnit(HeroOf(match)).Position = new Vector3(-15f, 0f, 0f);
        EntityId hovel = SnaggletoothStage.Building(match, ShippedSnaggletooths.Hovel, 5f);
        EntityId own = Worker(match, 5f, -3f, SideId.Cyan);
        Assert.True(TestOrders.OnBuilding(match, MatchOrderKind.SetCranked, hovel, 1).Succeeded);

        TestDamage.Destroy(match, hovel, _attackerAt);

        Assert.Equal(_full - CrankBlast, HpOf(match, own));
    }

    [Fact]
    public void OneItsOwnerDemolishesNeitherBlowsUpNorLeavesScrap()
    {
        Match match = With();
        EntityId hovel = SnaggletoothStage.Building(match, ShippedSnaggletooths.Hovel, 5f);
        EntityId enemy = Worker(match, 5f, 3f, SideId.Orange);

        Assert.True(TestOrders.OnBuilding(match, MatchOrderKind.Demolish, hovel).Succeeded);

        Assert.False(match.TryGetBuilding(hovel, out _));
        Assert.Equal(_full, HpOf(match, enemy));
        Assert.Empty(match.Piles);
    }

    [Fact]
    public void HerSidesBuildingsNearHerLeaveMoreScrap()
    {
        Match match = With();
        EntityId near = SnaggletoothStage.Building(match, ShippedSnaggletooths.ScrapWorkshop, 5f);
        EntityId far = SnaggletoothStage.Building(match, ShippedSnaggletooths.ScrapWorkshop, -15f);
        EntityId theirs = SnaggletoothStage.Building(match, ShippedSnaggletooths.ScrapWorkshop, -5f, 0f, SideId.Orange);

        TestDamage.Destroy(match, near);
        TestDamage.Destroy(match, far);
        TestDamage.Destroy(match, theirs, new Vector3(-5f, 0f, -4f));

        int richer = (int)(_wreck * ShippedDefinitions.Effect<RicherWrecks>(ShippedHeroes.Fizz).Factor);
        Assert.Equal([richer, _wreck, _wreck], match.Piles.Where(pile => pile.Amount > 2).Select(pile => pile.Amount));
    }

    [Fact]
    public void BothEndWhenSheIsDead()
    {
        Match match = With();
        EntityId workshop = SnaggletoothStage.Building(match, ShippedSnaggletooths.ScrapWorkshop, 5f);
        EntityId enemy = Worker(match, 5f, 3.5f, SideId.Orange);
        TestHeroes.Kill(match, HeroOf(match));

        TestDamage.Destroy(match, workshop, _attackerAt);

        Assert.Equal(_full, HpOf(match, enemy));
        Assert.Equal(_wreck, Assert.Single(match.Piles).Amount);
    }

    private static int CrankBlast => ShippedDefinitions.Building(ShippedSnaggletooths.Hovel).Crank!.BlastDamage;

    private static Match With()
    {
        Match match = SnaggletoothStage.OnFlatGround();
        SnaggletoothStage.Unit(match, ShippedHeroes.Fizz, 0f);
        return match;
    }

    private static EntityId HeroOf(Match match) => TestHeroes.HeroOf(match)!.Id;

    private static EntityId Worker(Match match, float x, float z, SideId side) => SnaggletoothStage.Unit(match, ShippedSnaggletooths.Worker, x, z, side);

    private static int HpOf(Match match, EntityId unit) => match.TryGetUnit(unit, out Simulation.Units.UnitState found) ? found.Hp : 0;
}
