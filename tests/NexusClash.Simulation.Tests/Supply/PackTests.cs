using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using NexusClash.Simulation.Bot;
using NexusClash.Simulation.Combat;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Goods;
using NexusClash.Simulation.Matches;
using NexusClash.Simulation.Orders;
using NexusClash.Simulation.Runner;
using NexusClash.Simulation.Tests.Shared;
using NexusClash.Simulation.Units;
using NexusClash.Simulation.Views;
using Xunit;

namespace NexusClash.Simulation.Tests.Supply;

/// <summary>What fighters carry in a Match mode with supply, how they run out of it and get more. The conservation check of <see cref="ScenarioKeyframes"/> runs after every tick here too.</summary>
public sealed class PackTests
{
    private static readonly DefinitionId _rations = new("rations");

    /// <summary>Far from everything Cyan has.</summary>
    private static readonly Vector3 _front = new(12f, 0f, 0f);

    /// <summary>A colony that ate what it started with.</summary>
    private static Match BeginWithoutFood(params string[] changes)
    {
        Match match = TestColonies.Begin(changes: changes);
        TestColonies.Empty(match, TestColonies.HqOf(match), _rations);
        return match;
    }

    /// <summary>A Mage and a Guard attack a wall of a building with nothing at home for them: shots go first, then food. Then a Depot gets some of both.</summary>
    [Fact]
    public void AnArmyCutOffRunsDownInOrderNeverDiesOfItAndRecovers()
    {
        Match match = BeginWithoutFood("modes.long_combined.Supply.MealSeconds=40");
        TestColonies.Empty(match, TestColonies.HqOf(match), ShippedGoods.Mana);
        EntityId wall = match.AddBuilding(SideId.Orange, ShippedElarans.Barracks, _front + new Vector3(7f, 0f, 0f));
        EntityId mage = match.SpawnUnit(SideId.Cyan, ShippedElarans.Mage, _front);
        EntityId guard = match.SpawnUnit(SideId.Cyan, ShippedElarans.Guard, _front + new Vector3(0f, 0f, 2f));
        match.SetAmmo(mage, 3);
        TestOrders.For(match, MatchOrderKind.Attack, [mage, guard], wall);

        List<string> order = [];
        for (int tick = 0; tick < 90 * TickRate.TicksPerSecond && order.Count < 2; tick++)
        {
            Assert.All(new[] { mage, guard }, id => Assert.Equal(match.GetUnit(id).MaxHp, match.GetUnit(id).Hp));
            ScenarioKeyframes.Step(match);
            Mend(match, wall);
            Note(order, "no shots", match.GetUnit(mage).Weapon!.Ammo == 0);
            Note(order, "hungry", match.IsHungry(match.GetUnit(mage)));
        }

        Assert.Equal(["no shots", "hungry"], order);

        // It has walked up to the wall by now, and what it does by hand is less than a shot.
        int before = match.GetBuilding(wall).Hp;
        TestMatches.RunTicks(match, 10 * TickRate.TicksPerSecond);
        Assert.InRange(before - match.GetBuilding(wall).Hp, 1, int.MaxValue);
        Assert.Equal(CombatOrder.Attacking, match.GetUnit(mage).Weapon!.Order);
        Assert.True(match.GetUnit(mage).Weapon!.DamagePerShot < match.Definitions.GetUnit(ShippedElarans.Mage).Weapon!.Damage);

        EntityId depot = match.AddBuilding(SideId.Cyan, TestColonies.Depot, new Vector3(0f, 0f, 0f));
        match.StageGoods(depot, StoreRole.Depot, [new GoodAmount(ShippedGoods.Mana, 40), new GoodAmount(_rations, 10)]);
        Assert.True(TestMatches.RunUntil(match, () => match.GetUnit(mage) is { Weapon: { IsLoaded: true, Order: CombatOrder.Attacking } } unit && !match.IsHungry(unit), 60f));
        TestOrders.For(match, MatchOrderKind.Rearm, [guard]);
        Assert.True(TestMatches.RunUntil(match, () => match.IsSupplied(match.GetUnit(guard)), 30f));
    }

    /// <summary>A hungry one hits as hard as ever, only half as often, and gets no HP back at its HQ until it has eaten.</summary>
    [Fact]
    public void AHungryFighterAttacksSlowlyAndDoesNotRecover()
    {
        Match match = BeginWithoutFood();
        EntityId wall = match.AddBuilding(SideId.Orange, ShippedElarans.Barracks, _front + new Vector3(7f, 0f, 0f));
        EntityId guard = match.SpawnUnit(SideId.Cyan, ShippedElarans.Guard, _front + new Vector3(2.5f, 0f, 0f));
        int DamageIn(int seconds)
        {
            int hp = match.GetBuilding(wall).Hp;
            TestMatches.RunTicks(match, seconds * TickRate.TicksPerSecond);
            return hp - match.GetBuilding(wall).Hp;
        }

        TestOrders.For(match, MatchOrderKind.Attack, [guard], wall);
        DamageIn(3);
        int fed = DamageIn(10);
        match.SetFed(guard, 0f);
        Assert.InRange(DamageIn(10), (int)(fed * 0.4f), (int)(fed * 0.6f));

        EntityId hurt = match.SpawnUnit(SideId.Cyan, ShippedElarans.Guard, match.GetBuilding(TestColonies.HqOf(match)).Position + new Vector3(4f, 0f, 5f));
        match.SetFed(hurt, 0f);
        match.GetUnit(hurt).TakeDamage(20);
        int left = match.GetUnit(hurt).Hp;
        TestMatches.RunTicks(match, 15 * TickRate.TicksPerSecond);
        Assert.Equal(left, match.GetUnit(hurt).Hp);

        match.StageGoods(TestColonies.HqOf(match), StoreRole.Depot, [new GoodAmount(_rations, 5)]);
        Assert.True(TestMatches.RunUntil(match, () => match.GetUnit(hurt).Hp > left, 20f));
    }

    /// <summary>An Idle fighter near a Depot goes there before it has run out and comes back; one further off stays until it is hungry.</summary>
    [Fact]
    public void AnIdleFighterFillsItsPackAndGoesBackToItsPost()
    {
        Match match = TestColonies.Begin();
        EntityId depot = match.AddBuilding(SideId.Cyan, TestColonies.Depot, new Vector3(0f, 0f, 0f));
        match.StageGoods(depot, StoreRole.Depot, [new GoodAmount(_rations, 10)]);
        Vector3 near = new(9f, 0f, 0f);
        Vector3 far = new(26f, 0f, 0f);
        EntityId neighbour = match.SpawnUnit(SideId.Cyan, ShippedElarans.Guard, near);
        EntityId outpost = match.SpawnUnit(SideId.Cyan, ShippedElarans.Guard, far);

        Assert.True(TestMatches.RunUntil(match, () => match.IsSupplied(match.GetUnit(neighbour)) && match.IsUnitIdle(neighbour), 30f));
        Assert.True(Vector3.Distance(match.GetUnit(neighbour).Position, near) < 2f);
        Assert.False(match.IsSupplied(match.GetUnit(outpost)));
        Assert.True(Vector3.Distance(match.GetUnit(outpost).Position, far) < 1f);

        match.SetFed(outpost, 1f);
        Assert.True(TestMatches.RunUntil(match, () => match.IsSupplied(match.GetUnit(outpost)) && match.IsUnitIdle(outpost), 60f));
        Assert.True(Vector3.Distance(match.GetUnit(outpost).Position, far) < 2f);
    }

    /// <summary>Two hungry fighters set off for the only meal. The one that comes too late goes back and stays there a while, though more is cooked meanwhile.</summary>
    [Fact]
    public void WhoComesTooLateForAMealDoesNotWalkToAndFro()
    {
        Match match = BeginWithoutFood("modes.long_combined.Supply.WaitSeconds=60");
        EntityId depot = match.AddBuilding(SideId.Cyan, TestColonies.Depot, new Vector3(0f, 0f, 0f));
        match.StageGoods(depot, StoreRole.Depot, [new GoodAmount(_rations, 1)]);
        Vector3 post = new(14f, 0f, 0f);
        EntityId first = match.SpawnUnit(SideId.Cyan, ShippedElarans.Guard, new Vector3(9f, 0f, 0f));
        EntityId late = match.SpawnUnit(SideId.Cyan, ShippedElarans.Guard, post);
        match.SetFed(first, 0f);
        match.SetFed(late, 0f);
        Assert.True(TestMatches.RunUntil(match, () => match.GetUnit(late).Weapon!.Order == CombatOrder.Rearming, 5f));
        Assert.True(TestMatches.RunUntil(match, () => match.IsUnitIdle(late), 40f));
        Assert.True(match.IsHungry(match.GetUnit(late)) && !match.IsHungry(match.GetUnit(first)));

        match.StageGoods(depot, StoreRole.Depot, [new GoodAmount(_rations, 1)]);
        for (int tick = 0; tick < 10 * TickRate.TicksPerSecond; tick++)
        {
            ScenarioKeyframes.Step(match);
            Assert.True(Vector3.Distance(match.GetUnit(late).Position, post) < 2f);
        }
    }

    /// <summary>Whoever its Faction is, a new shooter, a new melee fighter and a Hero find what they fire and eat in the stores of their HQ. The Clankers eat nothing, and go on for as long as their batteries last.</summary>
    [Theory]
    [MemberData(nameof(ShippedFactionIds))]
    public void FightersAndHeroesOfEveryFactionFillUpAtTheirHq(string id)
    {
        DefinitionId faction = new(id);
        Match match = TestColonies.Begin(faction);
        EntityId hq = TestColonies.HqOf(match);
        UnitRecord[] fighters = [.. match.Definitions.Units.Where(unit => unit.Pack != null)];
        Assert.Contains(fighters, unit => unit.Hero != null);
        UpkeepRecord? food = match.FactionOf(SideId.Cyan).Food;
        Assert.Equal(faction == TestFactions.Clankers, food == null);

        DefinitionId[] needed = [.. fighters.Select(unit => unit.Weapon!.Magazine?.Good).OfType<DefinitionId>().Append(food?.OtherGood ?? food?.Good ?? default).Where(good => good != default).Distinct()];
        match.StageGoods(hq, StoreRole.Depot, [.. needed.Select(good => new GoodAmount(good, 300))]);
        Vector3 beside = match.GetBuilding(hq).Position + new Vector3(3f, 0f, 9f);
        EntityId[] units = [.. fighters.Where(unit => unit.Hero == null).Append(fighters.First(unit => unit.Hero != null))
            .Select((unit, i) => match.SpawnUnit(SideId.Cyan, unit.Id, beside + new Vector3((i % 4) * 1.5f, 0f, (i / 4) * 1.5f)))];

        Assert.True(TestMatches.RunUntil(match, () => units.All(unit => match.IsSupplied(match.GetUnit(unit))), 60f));
        Assert.All(units.Select(match.GetUnit), unit => Assert.Equal(
            unit.Battery != null ? (int)unit.Battery.SecondsLeft : food != null ? unit.Pack!.TicksOfFood / TickRate.TicksPerSecond : null,
            match.SecondsOfSupplyOf(unit)));
    }

    public static TheoryData<string> ShippedFactionIds() => [.. ShippedDefinitions.Create().Factions.Select(faction => faction.Id.Value)];

    /// <summary>Meals are Goods until they are eaten: a dead fighter's lie on the ground, and one that Retrains hands them in. The check after every tick counts them.</summary>
    [Fact]
    public void MealsStayInTheMatchWhenTheirFighterDies()
    {
        Match match = TestColonies.Begin();
        EntityId depot = match.AddBuilding(SideId.Cyan, TestColonies.Depot, new Vector3(0f, 0f, 0f));
        match.StageGoods(depot, StoreRole.Depot, [new GoodAmount(_rations, 1)]);
        EntityId guard = match.SpawnUnit(SideId.Cyan, ShippedElarans.Guard, new Vector3(4f, 0f, 0f));
        Assert.True(TestMatches.RunUntil(match, () => match.GetUnit(guard).Pack!.Meals == 1, 20f));

        TestMatches.Order(match, SideId.Cyan, MatchOrder.DebugDestroy(SideId.Cyan, guard));

        Assert.Equal(new GoodAmount(_rations, 1), Assert.Single(match.Piles.Select(pile => new GoodAmount(pile.Good, pile.Amount))));
    }

    /// <summary>What the HUD of its own Side shows, and nobody else's.</summary>
    [Fact]
    public void ItsSideSeesHowLongAFighterCanStayOut()
    {
        Match match = BeginWithoutFood();
        EntityId guard = match.SpawnUnit(SideId.Cyan, ShippedElarans.Guard, _front);
        match.SetFed(guard, 90f);

        SupplyView? Seen(SideId side) => Observer.Observe(match, Viewer.Of(side)).Units.Single(unit => unit.Id == guard).Detail?.Supply;

        Assert.Equal(new SupplyView(90, 0, IsHungry: false), Seen(SideId.Cyan));
        Assert.Null(Seen(SideId.Orange));
        Assert.Equal(OrderRejection.NoSupplyInReach, TestOrders.For(match, MatchOrderKind.Rearm, [guard]).Rejection);
    }

    /// <summary>A Bot's army without a shot or a meal anywhere still goes out and fights, by hand and hungry, instead of waiting for what won't come.</summary>
    [Fact]
    public void ABotsArmyWithoutSuppliesStillAttacks()
    {
        Match match = TestColonies.Begin();
        EntityId enemy = match.AddBuilding(SideId.Orange, match.FactionOf(SideId.Orange).Hq, new Vector3(20f, 0f, 0f));
        TestColonies.Empty(match, TestColonies.HqOf(match), ShippedGoods.Mana);
        for (int i = 0; i < 16; i++)
        {
            match.SetFed(match.SpawnUnit(SideId.Cyan, i % 2 == 0 ? ShippedElarans.Mage : ShippedElarans.Guard, new Vector3(-10f + (i % 4 * 1.5f), 0f, 9f + (i / 4 * 1.5f))), 0f);
        }

        MatchRunner runner = new(match, [new MatchBot(SideId.Cyan)], record: false);
        int hp = match.GetBuilding(enemy).Hp;
        for (int tick = 0; tick < 600 * TickRate.TicksPerSecond && match.GetBuilding(enemy).Hp == hp; tick++)
        {
            runner.Step();
        }

        Assert.True(match.GetBuilding(enemy).Hp < hp);
    }

    private static void Note(List<string> order, string what, bool happened)
    {
        if (happened && !order.Contains(what))
        {
            order.Add(what);
        }
    }

    /// <summary>Keeps <paramref name="building"/> standing however long they hit it.</summary>
    private static void Mend(Match match, EntityId building)
    {
        if (match.GetBuilding(building).Hp < match.GetBuilding(building).MaxHp / 2)
        {
            match.GetBuilding(building).Repair(match.GetBuilding(building).MaxHp);
        }
    }
}
