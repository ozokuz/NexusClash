using System.Linq;
using NexusClash.Simulation.Combat;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Matches;
using NexusClash.Simulation.Orders;
using NexusClash.Simulation.Tests.Shared;
using NexusClash.Simulation.Units;
using NexusClash.Simulation.Views;
using Xunit;

namespace NexusClash.Simulation.Tests.Economy;

/// <summary>In a Match mode without combat nobody can hurt anybody, and nothing that is only for fighting is offered.</summary>
public sealed class CombatOffTests
{
    [Fact]
    public void NoFactionIsOfferedAFighterAWeaponOrABuildingOnlyForFighting()
    {
        MatchDefinitions all = ShippedDefinitions.Create();
        MatchDefinitions peaceful = all.PlayedIn(TestEconomy.Mode);
        DefinitionId[] fighters = [.. all.Units.Where(unit => unit.IsCombatUnit).Select(unit => unit.Id)];

        Assert.NotEmpty(fighters);
        Assert.DoesNotContain(peaceful.Units, unit => unit.Weapon != null);
        Assert.DoesNotContain(peaceful.Buildings, building => building.WeaponDamage > 0 || building.Produces.Any(fighters.Contains) || building.Retrains.Any(change => fighters.Contains(change.To)));
        Assert.DoesNotContain(peaceful.Factions, faction => faction.OpeningUnits.Any(opening => fighters.Contains(opening.Unit)));
        Assert.DoesNotContain(new DefinitionId("turret"), peaceful.Factions[0].Buildings);

        // Everybody can still open and work.
        Assert.All(peaceful.Factions, faction => Assert.Contains(faction.Buildings, building => peaceful.GetBuilding(building) is { IsProductionBuilding: true } or { Arrivals: not null }));
        Assert.Same(all, all.PlayedIn(TestMatches.ShortCombat));
        Assert.Null(TestHoarders.AddTo(all).PlayedIn(TestEconomy.Mode).GetFaction(TestHoarders.Hoarders).Hoard);
    }

    /// <summary>Ammo and Mana: without a fight nobody uses them, and the Market doesn't take them.</summary>
    [Fact]
    public void WhatIsOnlyFiredIsNeitherMadeNorHeld()
    {
        MatchDefinitions priced = ShippedDefinitions.Create();
        priced = priced.With(goods: [.. priced.Goods.Select(good => good.Id == ShippedGoods.Mana ? good with { Price = 6, NormalShelf = 60 } : good.Id == ShippedGoods.Ammo ? good with { Price = 0, NormalShelf = 0 } : good)]);

        MatchDefinitions peaceful = priced.With(modes: [TestEconomy.Mode]).PlayedIn(TestEconomy.Mode).ReachableBy([TestFactions.Clankers, ShippedElarans.Id], []);

        Assert.DoesNotContain(TestMatches.MunitionsFactory, peaceful.Factions[0].Buildings);
        Assert.Contains(TestMatches.MetalFactory, peaceful.Factions[0].Buildings);
        Assert.DoesNotContain(peaceful.Goods, good => good.Id == ShippedGoods.Ammo);

        // Unless it can be sold.
        Assert.Contains(ShippedElarans.ManaWell, peaceful.Factions[1].Buildings);
    }

    /// <summary>
    /// Each Faction alone, on both worlds. A recipe of another Match mode, such as that of Nexus Cores from Mana, must not bring back a factory that
    /// only served weapons, and a Bot must not go for a building that isn't offered.
    /// </summary>
    [Fact]
    public void EveryShippedFactionCanPlayAModeWithoutCombat()
    {
        MatchDefinitions shipped = ShippedDefinitions.Create();
        foreach (MatchModeRecord mode in shipped.Modes.Where(mode => mode.IsCombatOff))
        {
            foreach (EnvironmentRecord world in shipped.Environments)
            {
                foreach (DefinitionId id in shipped.Factions.Select(faction => faction.Id))
                {
                    // As the game narrows them, and as the match itself plays them after that.
                    MatchDefinitions held = shipped.ReachableBy([id], world.PlayedIn(mode.Id).RawResources.Select(resource => resource.Good), mode.Id);
                    FactionRecord shown = held.Factions[0];
                    held = held.PlayedIn(held.ModeOrDefault(mode.Id));
                    FactionRecord faction = held.Factions[0];

                    Assert.Equal(shown.Buildings, faction.Buildings);
                    Assert.NotNull(faction.Upkeep);
                    Assert.All(faction.Buildings.Where(building => held.RecipesOf(building).Count > 0), building =>
                        Assert.Contains(held.RecipesOf(building), recipe => held.GetGood(recipe.MainGood).IsOnMarket));
                    Assert.All(faction.Buildings.Where(building => shipped.GetBuilding(building).WeaponDamage > 0), building => Assert.NotNull(held.GetBuilding(building).HeroHome));
                    Assert.All(faction.BotPlan.Opening.Concat(faction.BotPlan.Expansions.Select(expansion => expansion.Building)), building => Assert.True(faction.CanPlace(building), $"{id} can't place {building}."));
                }
            }
        }
    }

    [Fact]
    public void NoUnitCanAttackAndNothingIsHurt()
    {
        Match match = TestEconomy.OnFlatGround();
        EntityId fighter = match.SpawnUnit(SideId.Cyan, TestMatches.CombatRobot, new(0f, 0f, 0f));
        EntityId target = match.SpawnUnit(SideId.Orange, TestMatches.Worker, new(2f, 0f, 0f));

        OrderOutcome attack = TestMatches.Order(match, SideId.Cyan, MatchOrder.ForUnits(MatchOrderKind.Attack, SideId.Cyan, [fighter], target));
        OrderOutcome attackMove = TestMatches.Order(match, SideId.Cyan, MatchOrder.GroupMove(MatchOrderKind.AttackMove, SideId.Cyan, [fighter], new(4f, 0f, 0f), 1f, 1f));
        TestMatches.RunTicks(match, 5 * TickRate.TicksPerSecond);

        Assert.Equal(OrderRejection.CombatIsOff, attack.Rejection);
        Assert.Equal(OrderRejection.CombatIsOff, attackMove.Rejection);
        Assert.Equal(match.Definitions.GetUnit(TestMatches.Worker).MaxHp, match.GetUnit(target).Hp);
    }

    [Fact]
    public void WhatIsNeutralHurtsNobodyAndIsNotHurt()
    {
        Match match = TestEconomy.OnFlatGround();
        EntityId fighter = match.SpawnUnit(SideId.Cyan, TestMatches.CombatRobot, new(0f, 0f, 0f));
        EntityId guard = match.SpawnNeutral(TestMatches.CombatRobot, new(2f, 0f, 0f), NeutralGoal.Guard(8f, 10f));
        EntityId turret = match.AddBuilding(SideId.Neutral, TestMatches.Turret, new System.Numerics.Vector3(0f, 0f, 5f));

        Assert.Equal(OrderRejection.CombatIsOff, TestOrders.For(match, MatchOrderKind.Attack, [fighter], guard).Rejection);
        Assert.Equal(OrderRejection.CombatIsOff, TestOrders.For(match, MatchOrderKind.Attack, [fighter], turret).Rejection);
        TestMatches.RunTicks(match, 5 * TickRate.TicksPerSecond);

        Assert.All(new[] { fighter, guard }, unit => Assert.Equal(match.GetUnit(unit).MaxHp, match.GetUnit(unit).Hp));
        Assert.Equal(match.GetBuilding(turret).MaxHp, match.GetBuilding(turret).Hp);
    }

    [Fact]
    public void NobodyCanSteal()
    {
        MatchDefinitions peaceful = TestThieves.AddTo(TestEconomy.Definitions()).PlayedIn(TestEconomy.Mode);
        Match match = TestEconomy.OnFlatGround();
        EntityId unit = match.SpawnUnit(SideId.Cyan, TestMatches.Worker, new(0f, 0f, 0f));
        EntityId hq = match.AddBuilding(SideId.Orange, TestMatches.Hq, new System.Numerics.Vector3(8f, 0f, 0f));

        Assert.DoesNotContain(peaceful.Units, one => one.Stealing != null);
        Assert.Empty(peaceful.GetFaction(TestThieves.Thieves).OpeningUnits);
        Assert.DoesNotContain(TestThieves.Stall, peaceful.GetFaction(TestThieves.Thieves).Buildings);
        Assert.Equal(OrderRejection.CombatIsOff, TestOrders.For(match, MatchOrderKind.Steal, [unit], hq).Rejection);
    }

    [Fact]
    public void AHeroKeepsItsWorkAbilitiesOnly()
    {
        MatchStartSettings settings = new(MatchFormat.OneVsOne, 7) { MapSize = new(32f, 32f) };
        Match match = new(settings, ShippedDefinitions.For().With(modes: [TestEconomy.Mode]), TestMaps.FlatPathfinder(32, 32));
        EntityId hero = match.SpawnUnit(SideId.Cyan, ShippedHeroes.Foreman, new(0f, 0f, 0f));

        Assert.Equal(OrderRejection.CombatIsOff, TestHeroes.Cast(match, hero, AbilitySlot.FirstCombat, new(3f, 0f, 0f)).Rejection);
        Assert.Equal(OrderRejection.CombatIsOff, TestHeroes.Cast(match, hero, AbilitySlot.SecondCombat, new(3f, 0f, 0f)).Rejection);
        Assert.NotEqual(OrderRejection.CombatIsOff, TestHeroes.Cast(match, hero, AbilitySlot.Support, new(3f, 0f, 0f)).Rejection);
    }

    /// <summary>He has no weapon and nobody steals, so his two support abilities have only their second meanings, which leave a rival's building alone.</summary>
    [Fact]
    public void JackdawFinchNeitherFightsStealsNorBreaksBuildings()
    {
        Match match = TestHeroes.Match(ShippedBlackquill.Id, definitions: ShippedDefinitions.Create().With(modes: [TestEconomy.Mode]));
        EntityId hero = match.SpawnUnit(SideId.Cyan, ShippedHeroes.JackdawFinch, new(0f, 0f, 0f));
        EntityId hq = match.AddBuilding(SideId.Orange, TestMatches.Hq, new System.Numerics.Vector3(5f, 0f, 0f));
        TestMatches.RunTicks(match, 10 * TickRate.TicksPerSecond);
        HeroRecord record = ShippedDefinitions.Unit(ShippedHeroes.JackdawFinch).Hero!;

        Assert.All(System.Enum.GetValues<AbilitySlot>(), slot => Assert.False(match.Mode.Allows(record.AbilityIn(slot)!, slot)));
        Assert.Equal(OrderRejection.InvalidTarget, TestHeroes.Cast(match, hero, AbilitySlot.Support, target: hq).Rejection);
        Assert.False(Observer.Observe(match, Viewer.Of(SideId.Cyan)).Units.Single(unit => unit.Id == hero).Conditions.HasFlag(UnitConditionFlags.OnGuard));
    }

    /// <summary>Goods nobody made, gathered or paid for would undercut the Market.</summary>
    [Fact]
    public void ATaxBringsInNothingWhereGoodsAreTraded()
    {
        // A Hero with no second meaning for it.
        MatchDefinitions shipped = ShippedDefinitions.Create();
        UnitRecord skitch = shipped.GetUnit(ShippedHeroes.Skitch);
        skitch = skitch with { Hero = new HeroRecord([.. skitch.Hero!.Abilities.Select(ability => ability with { WithoutCombat = null })]) };
        Match match = TestHeroes.Match(ShippedCinderhoard.Id, definitions: shipped.With(units: [.. shipped.Units.Select(unit => unit.Id == skitch.Id ? skitch : unit)], modes: [TestEconomy.Mode]));
        EntityId hero = match.SpawnUnit(SideId.Cyan, ShippedHeroes.Skitch, new(0f, 0f, 0f));

        Assert.Equal(OrderRejection.NotCastable, TestHeroes.Cast(match, hero, AbilitySlot.Support).Rejection);
    }

    /// <summary>Without a Hoard she keeps one size; her nose and the Airlift, which takes what a Deposit nobody works holds, are work.</summary>
    [Fact]
    public void VexarraFetchesAndSmellsButNeitherBurnsNorFlies()
    {
        MatchStartSettings settings = new(MatchFormat.OneVsOne, 7) { MapSize = new(48f, 48f), Factions = [ShippedCinderhoard.Id, TestFactions.Clankers], FogOfWar = false };
        Match match = new(settings, ShippedDefinitions.Create().With(modes: [TestEconomy.Mode]), TestMaps.FlatPathfinder(48, 48));
        EntityId hero = match.SpawnUnit(SideId.Cyan, ShippedHeroes.Vexarra, new(0f, 0f, 0f));
        EntityId station = match.AddBuilding(SideId.Orange, TestMatches.Station, new System.Numerics.Vector3(-12f, 0f, 0f));
        EntityId wood = match.AddDeposit(ShippedGoods.Wood, new System.Numerics.Vector3(-17f, 0f, 0f), 100);
        EntityId worker = match.SpawnUnit(SideId.Orange, TestMatches.Worker, new(-15f, 0f, 3f));
        TestMatches.SetGoods(match, SideId.Cyan, ShippedGoods.Of(wood: 30, ore: 60));

        Assert.Equal(OrderRejection.CombatIsOff, TestHeroes.Cast(match, hero, AbilitySlot.FirstCombat, new(3f, 0f, 0f)).Rejection);
        Assert.Equal(OrderRejection.CombatIsOff, TestHeroes.Cast(match, hero, AbilitySlot.SecondCombat, new(3f, 0f, 0f)).Rejection);
        Assert.True(TestOrders.For(match, MatchOrderKind.AssignWorker, [worker], station).Succeeded);
        TestMatches.RunTicks(match, 45 * TickRate.TicksPerSecond);
        Assert.Equal(ShippedGoods.Wood, Assert.Single(match.GetUnit(hero).Hero!.Scents).Good);
        Assert.Equal(ShippedDefinitions.Unit(ShippedHeroes.Vexarra).MaxHp, match.GetUnit(hero).MaxHp);

        Assert.Equal(OrderRejection.DepositNotFree, TestHeroes.Cast(match, hero, AbilitySlot.Support, target: wood).Rejection);
        wood = match.AddDeposit(ShippedGoods.Wood, new System.Numerics.Vector3(17f, 0f, 0f), 100);
        TestMatches.RunTicks(match, 1);
        int left = match.GetDeposit(wood).RemainingYield;
        TestHeroes.MustCast(match, hero, AbilitySlot.Support, target: wood);
        Assert.True(match.GetDeposit(wood).RemainingYield < left - 10);
        Assert.True(TestMatches.RunUntil(match, () => match.TryGetUnit(hero, out _), 10f));
        Assert.NotNull(TestHeroes.HeroOf(match));
    }
}
