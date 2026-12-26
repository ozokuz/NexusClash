using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using System.Reflection;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Goods;
using NexusClash.Simulation.Matches;
using NexusClash.Simulation.Orders;
using NexusClash.Simulation.Tests.Shared;
using Xunit;

namespace NexusClash.Simulation.Tests.Supply;

/// <summary>Depots at the front, buildings that mend from their trays, and the slower fights of a Match mode with supply.</summary>
public sealed class SupplyTests
{
    private static readonly DefinitionId _frontDepot = new("front_depot");
    private static readonly DefinitionId _rations = new("rations");
    private static readonly MatchDefinitions _shipped = ShippedDefinitions.Create();

    /// <summary>A new Front Depot between the HQ and the enemy: its haulers fetch from the HQ what fighters need, shots first, and leave the rest of the room for everything else.</summary>
    [Fact]
    public void AFrontDepotFillsWithShotsThenFoodUpToTheirShares()
    {
        Match match = TestColonies.Begin(haulers: 0, changes: "buildings.front_depot.DepotRoom=16");
        EntityId hq = TestColonies.HqOf(match);
        match.StageGoods(hq, StoreRole.Depot, [new GoodAmount(ShippedGoods.Mana, 60), new GoodAmount(_rations, 60)]);
        EntityId front = match.AddBuilding(SideId.Cyan, _frontDepot, match.GetBuilding(hq).Position + new Vector3(11f, 0f, 0f));

        Assert.True(TestMatches.RunUntil(match, () => At(front, ShippedGoods.Mana) == 8, 60f));
        Assert.True(At(front, _rations) < 4);
        Assert.True(TestMatches.RunUntil(match, () => At(front, _rations) == 4, 60f));
        TestMatches.RunTicks(match, 10 * TickRate.TicksPerSecond);
        Assert.Equal(12, TestColonies.In(match, front, StoreRole.Depot).Total);

        // One that is not at the front leaves it to its Side to send it something.
        Assert.True(TestMatches.Order(match, SideId.Cyan, MatchOrder.SetFront(SideId.Cyan, front, false)).Succeeded);
        Assert.Equal(OrderRejection.NotADepot, TestMatches.Order(match, SideId.Cyan, MatchOrder.SetFront(SideId.Cyan, hq, true)).Rejection);
        TestColonies.Empty(match, front, ShippedGoods.Mana);
        TestMatches.RunTicks(match, 10 * TickRate.TicksPerSecond);
        Assert.Equal(0, At(front, ShippedGoods.Mana));

        int At(EntityId building, DefinitionId good) => TestColonies.In(match, building, StoreRole.Depot)[good];
    }

    /// <summary>A damaged house has no trays: its haulers bring it something, it mends with that and wants no more afterwards. One that Lightning broke is no different.</summary>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void ABuildingMendsOnlyWithWhatIsBroughtToIt(bool isBroken)
    {
        Match match = TestColonies.Begin();
        EntityId hq = TestColonies.HqOf(match);
        EntityId house = match.AddBuilding(SideId.Cyan, ShippedElarans.House, match.GetBuilding(hq).Position + new Vector3(0f, 0f, 9f));
        match.GetBuilding(house).TakeDamage(60, 0f);
        if (isBroken)
        {
            match.GetBuilding(house).Conditions.Break();
        }

        int hurt = match.GetBuilding(house).Hp;
        TestMatches.RunTicks(match, 15 * TickRate.TicksPerSecond);
        Assert.Equal(hurt, match.GetBuilding(house).Hp);

        match.Stores!.At(hq)!.Haulers = 2;
        int planks = TestColonies.In(match, hq, StoreRole.Depot)[TestColonies.Planks];
        Assert.True(TestMatches.RunUntil(match, () => !match.GetBuilding(house).IsDamaged, 60f));
        Assert.True(TestMatches.RunUntil(match, () => TestColonies.In(match, house, StoreRole.InTray).Total == 0 && match.Stores.Hauls.Count == 0, 30f));
        Assert.True(TestColonies.In(match, hq, StoreRole.Depot)[TestColonies.Planks] < planks);
        Assert.True(match.GetBuilding(house).IsStanding);
    }

    /// <summary>An HQ mends while it is hit, until it has nothing left to mend with.</summary>
    [Fact]
    public void AnHqMendsUnderFireWhileItIsSupplied()
    {
        Match match = TestColonies.Begin();
        EntityId hq = TestColonies.HqOf(match);
        int LostIn(int seconds)
        {
            int before = match.GetBuilding(hq).Hp;
            for (int i = 0; i < seconds; i++)
            {
                match.GetBuilding(hq).TakeDamage(10, 0f);
                TestMatches.RunTicks(match, TickRate.TicksPerSecond);
            }

            return before - match.GetBuilding(hq).Hp;
        }

        Assert.True(LostIn(10) < 20);
        TestColonies.Empty(match, hq);
        LostIn(5);
        Assert.Equal(100, LostIn(10));
    }

    /// <summary>The scaled numbers are the match's own definitions, they are scaled once however often a mode is worked in, and a mode without a pace keeps what is shipped.</summary>
    [Fact]
    public void AModesPaceIsWorkedIntoTheDefinitionsOnce()
    {
        MatchModeRecord mode = _shipped.ModeOrDefault(TestColonies.Mode);
        MatchDefinitions once = _shipped.PlayedIn(mode);
        UnitRecord shipped = _shipped.GetUnit(ShippedElarans.Mage);
        UnitRecord mage = once.GetUnit(ShippedElarans.Mage);

        Assert.True(mage.Speed < shipped.Speed && mage.MaxHp > shipped.MaxHp && mage.Weapon!.Damage < shipped.Weapon!.Damage);
        Assert.Equal(mage, once.PlayedIn(once.ModeOrDefault(mode.Id)).GetUnit(ShippedElarans.Mage));
        Assert.Equal(mage, TestColonies.Begin().Definitions.GetUnit(ShippedElarans.Mage));
        Assert.Equal(shipped, _shipped.PlayedIn(_shipped.ModeOrDefault(new("short_combat"))).GetUnit(ShippedElarans.Mage));
    }

    /// <summary>An ability somebody adds with a number called Damage has to have its line in <see cref="PaceRecord"/> too.</summary>
    [Fact]
    public void EveryDamageOfAnAbilityIsSlowedDown()
    {
        MatchDefinitions played = _shipped.PlayedIn(_shipped.ModeOrDefault(TestColonies.Mode));
        List<string> forgotten = [];
        foreach (UnitRecord hero in _shipped.Units.Where(unit => unit.Hero != null && played.HasUnit(unit.Id)))
        {
            for (int i = 0; i < hero.Hero!.Abilities.Count; i++)
            {
                object shipped = hero.Hero.Abilities[i].Effect;
                object slowed = played.GetUnit(hero.Id).Hero!.Abilities[i].Effect;
                forgotten.AddRange(shipped.GetType().GetProperties(BindingFlags.Public | BindingFlags.Instance)
                    .Where(number => number.PropertyType == typeof(int) && number.Name.Contains("Damage") && number.GetValue(shipped) is > 3 and var value && value.Equals(number.GetValue(slowed)))
                    .Select(number => $"{shipped.GetType().Name}.{number.Name}"));
            }
        }

        Assert.Empty(forgotten);
    }
}
