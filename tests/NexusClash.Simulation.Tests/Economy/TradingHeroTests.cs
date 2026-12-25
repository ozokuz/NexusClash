using System.Linq;
using System.Numerics;
using NexusClash.Simulation.Buildings;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Economy;
using NexusClash.Simulation.Goods;
using NexusClash.Simulation.Matches;
using NexusClash.Simulation.Orders;
using NexusClash.Simulation.Tests.Shared;
using NexusClash.Simulation.Views;
using Xunit;

namespace NexusClash.Simulation.Tests.Economy;

/// <summary>Heroes in a Match mode without combat: what their building costs, and what they can do.</summary>
public sealed class TradingHeroTests
{
    private static readonly Vector3 _site = new(-8f, 0f, 0f);

    [Fact]
    public void AHeroBuildingCostsCreditsFromTheStartOfGrowth()
    {
        Match match = TestTradingHero.OnFlatGround(TestTradingHero.Definitions());
        Credits before = TestLand.CreditsOf(match, SideId.Cyan);
        GoodAmounts goods = TestMatches.GoodsOf(match, SideId.Cyan);

        Assert.Equal((PlacementRejection.TooEarlyForHero, OrderRejection.TooEarlyForHero), (Previewed(match), Place(match)));
        TestLand.RunSeconds(match, TestTradingHero.FromSeconds);
        Assert.Equal(PlacementRejection.None, Previewed(match));
        Assert.Equal(OrderRejection.None, Place(match));

        Assert.Equal(Credits.Of(TestTradingHero.HomeCredits), before - TestLand.CreditsOf(match, SideId.Cyan));
        Assert.Equal(goods, TestMatches.GoodsOf(match, SideId.Cyan));
        Assert.Equal(0, match.ClaimsInUseOf(SideId.Cyan));
    }

    /// <summary>A Side borrows for it like for anything else. The price comes back with a site nobody worked on, but not once the Hero is there.</summary>
    [Fact]
    public void WhatAHeroBuildingCostIsGoneOnceItsHeroIsThere()
    {
        Match match = TestTradingHero.OnFlatGround(TestTradingHero.Definitions());
        TestLand.RunSeconds(match, TestTradingHero.FromSeconds);
        TestDebt.Give(match, SideId.Cyan, 0, []);
        Assert.Equal((PlacementRejection.NotEnoughCredits, OrderRejection.NotEnoughCredits), (Previewed(match), Place(match)));

        TestDebt.Give(match, SideId.Cyan, TestTradingHero.HomeCredits, []);
        Assert.Equal(OrderRejection.None, Place(match));
        TakeDown(match);
        Assert.Equal(Credits.Of(TestTradingHero.HomeCredits), TestLand.CreditsOf(match, SideId.Cyan));

        Assert.Equal(OrderRejection.None, Place(match));
        match.FinishConstruction(match.Buildings.Single().Id);
        TestLand.RunSeconds(match, 1);
        Assert.Equal(TestTradingHero.Id, TestHeroes.HeroOf(match)!.Definition);
        Assert.Equal(Credits.Of(TestTradingHero.HomeCredits / 2), match.WorthOf(SideId.Cyan)!.Value.Buildings);
        TakeDown(match);
        Assert.Equal(default, TestLand.CreditsOf(match, SideId.Cyan));
    }

    /// <summary>Only the two support abilities are left, as what they mean here, and the cast is as slow as the mode says. With combat nothing of that is there.</summary>
    [Fact]
    public void ASupportAbilityForCombatMeansSomethingElseWithoutIt()
    {
        MatchDefinitions all = TestTradingHero.Definitions(cast: new TaxSales(500));
        HeroRecord traded = all.PlayedIn(all.ModeOrDefault(TestEconomy.Mode.Id)).GetUnit(TestTradingHero.Id).Hero!;
        HeroRecord fought = all.ReachableBy([TestFactions.Clankers], []).GetUnit(TestTradingHero.Id).Hero!;

        Assert.All(traded.Abilities.Take(3), ability => Assert.IsType<SwitchedOff>(ability.Effect));
        Assert.Equal((TestTradingHero.SecondCast, TestTradingHero.CooldownSeconds), (traded.Abilities[4].Id, (int)traded.Abilities[4].CooldownSeconds));
        Assert.Equal(
            all.GetUnit(TestTradingHero.Id).Hero!.Abilities.Select(ability => (ability.Id, ability.Effect, ability.CooldownSeconds)),
            fought.Abilities.Select(ability => (ability.Id, ability.Effect, ability.CooldownSeconds)));
        Assert.All(fought.Abilities, ability => Assert.Null(ability.WithoutCombat));
    }

    /// <summary>A new Hero needs a second meaning for a support ability whose effect isn't among these; add an effect here once it does something without combat.</summary>
    [Fact]
    public void BothSupportAbilitiesOfEveryShippedHeroDoSomethingInShortEconomy()
    {
        System.Type[] useful =
        [
            typeof(WorkSpeedAura), typeof(WorkerSpeedAura), typeof(WorkBurst), typeof(PassiveHauling), typeof(CallBuilders), typeof(PortalPair), typeof(KickCranks), typeof(DeliveryScent),
            typeof(ArrivalsAtHero), typeof(ExtraNeighbours), typeof(KnownWays), typeof(KnownStockpiles),
            typeof(AffectUnits), typeof(LowerCost), typeof(OpenSooner), typeof(TakeApart), typeof(PostponeContract), typeof(TaxSales), typeof(FetchFromDeposit),
        ];
        MatchDefinitions shipped = ShippedDefinitions.Create();
        MatchDefinitions played = shipped.PlayedIn(shipped.Modes.Single(mode => mode.Economy?.Heroes != null));
        HeroRecord[] heroes = [.. played.Units.Select(unit => unit.Hero).OfType<HeroRecord>()];
        Assert.NotEmpty(heroes);
        Assert.All(heroes.SelectMany(hero => hero.Abilities.Skip(3)), ability => Assert.Contains(ability.Effect.GetType(), useful));
        AbilityEffect[] effects = [.. heroes.SelectMany(hero => hero.Abilities.Select(ability => ability.Effect))];
        Assert.All(effects.OfType<FetchFromDeposit>(), fetch => Assert.True(fetch.IsFair));
        Assert.All(effects.OfType<PassiveHauling>(), hauling => Assert.True(hauling.IsFair));
    }

    /// <summary>A rival's Hero shows through the Fog of war, and so does its cast; its other Units don't.</summary>
    [Fact]
    public void EverybodyKnowsWhereEveryHeroIs()
    {
        Match match = TestTradingHero.OnFlatGround(TestTradingHero.Definitions(cast: new AffectUnits(AffectedUnits.Self, 0f, [], [new UnitCondition(UnitConditionKind.MoveSpeed, 5f, 1.5f)])), fogOfWar: true);
        EntityId hero = TestTradingHero.Spawn(match, new Vector3(12f, 0f, 12f), SideId.Orange).Id;
        EntityId worker = match.SpawnUnit(SideId.Orange, TestMatches.Worker, new Vector3(12f, 0f, 9f));
        MatchView before = TestDeals.Seen(match, SideId.Cyan);
        Assert.True(before.TryGetUnit(hero, out UnitView seen));
        Assert.Null(seen.Detail);
        Assert.False(before.TryGetUnit(worker, out _));

        match.Submit(SideId.Orange, MatchOrder.CastAbility(SideId.Orange, hero, AbilitySlot.Support));
        TickResult tick = match.Step();
        Assert.Single(Observer.FilterEvents(tick.Events, before, match, Viewer.Of(SideId.Cyan)).OfType<AbilityCast>());
    }

    private static void TakeDown(Match match)
    {
        Assert.True(TestMatches.Order(match, SideId.Cyan, MatchOrder.ForBuilding(MatchOrderKind.Deconstruct, SideId.Cyan, match.Buildings.Single().Id)).Succeeded);
        Assert.True(TestMatches.RunUntil(match, () => match.Buildings.Count == 0, TestLand.TakeDownSeconds + 1));
    }

    private static PlacementRejection Previewed(Match match)
    {
        PlacementCheck check = match.CheckPlacement(SideId.Cyan, TestTradingHero.Home, _site);
        Assert.Equal(check, PlacementPreview.Check(TestDeals.Seen(match, SideId.Cyan), match.Definitions, match.Settings, SideId.Cyan, TestTradingHero.Home, _site));
        return check.Rejection;
    }

    private static OrderRejection Place(Match match) =>
        TestMatches.Order(match, SideId.Cyan, MatchOrder.PlaceBuilding(SideId.Cyan, TestTradingHero.Home, match.BuildGrid.Near(match.Definitions.GetBuilding(TestTradingHero.Home), _site))).Rejection;
}
