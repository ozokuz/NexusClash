using System.Linq;
using System.Numerics;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Economy;
using NexusClash.Simulation.Goods;
using NexusClash.Simulation.Matches;
using NexusClash.Simulation.Orders;
using NexusClash.Simulation.Tests.Shared;
using NexusClash.Simulation.Units;
using NexusClash.Simulation.Views;
using Xunit;

namespace NexusClash.Simulation.Tests.Economy;

/// <summary>What the support abilities of Heroes mean in a Match mode without combat, each on a test's own Hero.</summary>
public sealed class HeroTradeTests
{
    [Fact]
    public void AHeroMakesASwitchToAnotherRecipeShorter()
    {
        Match match = WithPassive(new LowerCost(LoweredCost.RecipeSwitch, 500, 0f));
        EntityId kitchen = match.AddBuilding(SideId.Cyan, TestNeighbourhood.Kitchen, TestNeighbourhood.Middle);

        Assert.Equal(TestMatches.ShortCombat.RecipeSwitchSeconds, Switch(match, kitchen, TestNeighbourhood.Stew), 0.1f);
        TestTradingHero.Spawn(match, new Vector3(12f, 0f, 12f));
        Assert.Equal(TestMatches.ShortCombat.RecipeSwitchSeconds / 2f, Switch(match, kitchen, TestNeighbourhood.Soup), 0.1f);
    }

    /// <summary>One without a distance would help everywhere; this one only beside the Hero, and only its own Side.</summary>
    [Fact]
    public void AHeroKeepsSmokeOffWhatIsNearIt()
    {
        Match match = WithPassive(new LowerCost(LoweredCost.Smoke, 0, 6f));
        EntityId kitchen = match.AddBuilding(SideId.Cyan, TestNeighbourhood.Kitchen, TestNeighbourhood.Middle);
        match.AddBuilding(SideId.Orange, TestMatches.MetalFactory, TestNeighbourhood.East);
        UnitState hero = TestTradingHero.Spawn(match, new Vector3(-3f, 0f, 0f));

        Assert.Equal(1f, match.WorkSpeedOf(match.GetBuilding(kitchen)));
        hero.Position = new Vector3(-12f, 0f, 0f);
        Assert.Equal(0.75f, match.WorkSpeedOf(match.GetBuilding(kitchen)));
    }

    [Fact]
    public void AHeroLowersWhatDebtAndABrokenContractCost()
    {
        Match lender = WithPassive(new LowerCost(LoweredCost.Interest, 500, 0f));
        TestTradingHero.Spawn(lender, new Vector3(12f, 0f, 12f));
        foreach (SideId side in (SideId[])[SideId.Cyan, SideId.Orange])
        {
            lender.AddBuilding(side, TestMatches.Hq, new Vector3(side == SideId.Cyan ? -8f : 8f, 0f, -8f));
            TestDebt.Give(lender, side, -50, ShippedGoods.Of(crystal: 40));
        }

        TestEconomy.RunToSettlement(lender);
        Assert.Equal((new Credits(-5250), new Credits(-5500)), (TestLand.CreditsOf(lender, SideId.Cyan), TestLand.CreditsOf(lender, SideId.Orange)));

        Match signer = TestDeals.OnFlatGround(definitions: TestTradingHero.Definitions(new LowerCost(LoweredCost.ContractPenalty, 500, 0f)));
        Contract contract = TestDeals.Sign(signer);
        TestTradingHero.Spawn(signer, new Vector3(12f, 0f, 12f));
        TestDebt.Give(signer, SideId.Cyan, 1000, []);
        TestMatches.RunTicks(signer, (int)(contract.DueAt - signer.Tick) + 1);
        Assert.Equal(Credits.Of(1000).Hundredths - (contract.Penalty.Hundredths / 2), TestLand.CreditsOf(signer, SideId.Cyan).Hundredths);
    }

    [Fact]
    public void ABuildingThatIsClosedOpensSooner()
    {
        Match match = WithCast(new OpenSooner(TestNeighbourhood.BiggerSeconds), AbilityTargeting.Building);
        EntityId kitchen = match.AddBuilding(SideId.Cyan, TestNeighbourhood.Kitchen, TestNeighbourhood.Middle);
        EntityId hero = TestTradingHero.Spawn(match, new Vector3(-6f, 0f, 0f)).Id;
        Assert.Equal(OrderRejection.NothingToAffect, TestHeroes.Cast(match, hero, AbilitySlot.Support, target: kitchen).Rejection);

        Assert.True(TestMatches.Order(match, SideId.Cyan, MatchOrder.MakeBigger(SideId.Cyan, kitchen)).Succeeded);
        TestHeroes.MustCast(match, hero, AbilitySlot.Support, target: kitchen);
        TestMatches.RunTicks(match, 2);
        Assert.True(match.GetBuilding(kitchen).Works.IsBigger);

        TestLand.RunSeconds(match, TestTradingHero.CooldownSeconds);
        TestMatches.Order(match, SideId.Cyan, MatchOrder.SwitchRecipe(SideId.Cyan, kitchen, TestNeighbourhood.Stew));
        float before = match.GetBuilding(kitchen).AutomaticFactory!.SwitchSecondsLeft;
        TestHeroes.MustCast(match, hero, AbilitySlot.Support, target: kitchen);
        Assert.Equal(before - TestNeighbourhood.BiggerSeconds, match.GetBuilding(kitchen).AutomaticFactory!.SwitchSecondsLeft, 0.1f);
    }

    [Fact]
    public void ABuildingTakenApartGivesBackWhatItCost()
    {
        Match match = WithCast(new TakeApart(), AbilityTargeting.Building);
        EntityId hero = TestTradingHero.Spawn(match, new Vector3(-6f, 0f, 0f)).Id;
        EntityId kitchen = match.AddBuilding(SideId.Cyan, TestNeighbourhood.Kitchen, TestNeighbourhood.Middle);
        EntityId home = match.AddBuilding(SideId.Cyan, TestTradingHero.Home, new Vector3(-10f, 0f, 4f));
        TestMatches.Order(match, SideId.Cyan, MatchOrder.ForBuilding(MatchOrderKind.PauseAutomaticFactory, SideId.Cyan, kitchen, 1));
        TestMatches.SetGoods(match, SideId.Cyan, []);

        // The Hero's own building was its price.
        Assert.Equal(OrderRejection.NothingToAffect, TestHeroes.Cast(match, hero, AbilitySlot.Support, target: home).Rejection);
        TestHeroes.MustCast(match, hero, AbilitySlot.Support, target: kitchen);
        Assert.Equal(match.Definitions.GetBuilding(TestNeighbourhood.Kitchen).Cost, TestMatches.GoodsOf(match, SideId.Cyan));
        Assert.Equal(0, match.ClaimsInUseOf(SideId.Cyan));
    }

    /// <summary>A rival's Stockpile and nothing else of it: not its books, nor its name where the Market keeps that back. Who owns the Hero's Side by now is told too.</summary>
    [Fact]
    public void AHeroTellsTheSeatItWorksForOfAStockpileAndNoMore()
    {
        Match match = TestTradingHero.OnFlatGround(TestTradingHero.Definitions(new KnownStockpiles()), MatchFormat.FreeForAllThree, fogOfWar: true);
        TestTradingHero.Spawn(match, new Vector3(0f, 0f, 0f));
        match.AddBuilding(SideId.Orange, TestMatches.OreStation, new Vector3(5f, 0f, 0f));
        TestMatches.RunTicks(match, 1);
        TestEconomy.Sell(match, ShippedGoods.Wood, 10, SideId.Orange);

        MatchView seen = TestDeals.Seen(match, SideId.Cyan);
        SideView rival = seen.SideOf(SideId.Orange)!;
        Assert.Equal(TestMatches.GoodsOf(match, SideId.Orange), rival.Goods);
        Assert.Equal((null, null, null), (rival.Books, rival.Broker, rival.MarketLines));
        Assert.Null(Assert.IsType<GoodTraded>(seen.Market!.Ticker[^1]).Side);

        SideId buyer = MatchFormats.Sides(MatchFormat.FreeForAllThree)[2];
        Assert.Null(TestDeals.Seen(match, buyer).SideOf(SideId.Orange)!.Goods);
        TestBuyouts.BuyOut(match, buyer, SideId.Cyan);
        Assert.Equal(TestMatches.GoodsOf(match, SideId.Orange), TestDeals.Seen(match, buyer).SideOf(SideId.Orange)!.Goods);
    }

    [Fact]
    public void AContractCanBePutOff()
    {
        Match match = TestDeals.OnFlatGround(definitions: TestTradingHero.Definitions(cast: new PostponeContract(5f)));
        EntityId hero = TestTradingHero.Spawn(match, new Vector3(12f, 0f, 12f)).Id;
        Assert.Equal(OrderRejection.NothingToAffect, TestHeroes.Cast(match, hero, AbilitySlot.Support).Rejection);

        Contract contract = TestDeals.Sign(match);
        TestHeroes.MustCast(match, hero, AbilitySlot.Support);
        Assert.Equal(contract with { DueAt = contract.DueAt + (5 * TickRate.TicksPerSecond) }, match.ContractOf(SideId.Cyan));
    }

    /// <summary>What the Hero's Side gets is what its rivals lose; a partner pays nothing.</summary>
    [Fact]
    public void ATaxOnSalesMovesCreditsFromRivals()
    {
        Match match = WithCast(new TaxSales(500), format: MatchFormat.TwoVsTwo);
        SideId[] sides = [.. MatchFormats.Sides(MatchFormat.TwoVsTwo)];
        SideId partner = MatchFormats.AlliesOf(MatchFormat.TwoVsTwo, SideId.Cyan).Single(side => side != SideId.Cyan);
        EntityId hero = TestTradingHero.Spawn(match, new Vector3(12f, 0f, 12f)).Id;
        Assert.Equal(OrderRejection.NothingToAffect, TestHeroes.Cast(match, hero, AbilitySlot.Support).Rejection);

        foreach (SideId side in sides)
        {
            TestEconomy.Sell(match, ShippedGoods.Wood, 10, side);
        }

        Credits[] before = [.. sides.Select(side => TestLand.CreditsOf(match, side))];
        Credits[] sales = [.. sides.Select(side => match.BooksOf(side)!.Sales)];
        TestHeroes.MustCast(match, hero, AbilitySlot.Support);

        Credits taken = default;
        for (int i = 0; i < sides.Length; i++)
        {
            if (sides[i] != SideId.Cyan)
            {
                Credits lost = before[i] - TestLand.CreditsOf(match, sides[i]);
                Assert.Equal(sides[i] == partner ? 0 : sales[i].Hundredths / 2, lost.Hundredths);
                taken += lost;
            }
        }

        Assert.Equal(taken, TestLand.CreditsOf(match, SideId.Cyan) - before[0]);
        Assert.Equal(taken, Assert.IsType<SalesTaxed>(TestDeals.Seen(match, SideId.Orange).Market!.Ticker[^1]).Amount);
    }

    /// <summary>It costs its Freight like what a Station there would bring, and leaves alone what somebody else works or what never runs out.</summary>
    [Fact]
    public void AFairAirliftPaysItsWayAndLeavesARivalsDepositAlone()
    {
        Match match = WithCast(new FetchFromDeposit(10, 1f, ReturnDistance: 16f, IsFair: true), AbilityTargeting.Deposit, range: 0f, edit: economy => economy with { Freight = new FreightRecord { HundredthsPerGood = 100, Cells = 10 } });
        match.AddBuilding(SideId.Cyan, TestMatches.Hq, new Vector3(-10f, 0f, -10f));
        EntityId wood = match.AddDeposit(ShippedGoods.Wood, new Vector3(10f, 0f, -10f), 100);
        EntityId ore = match.AddDeposit(ShippedGoods.Ore, new Vector3(10f, 0f, 10f), 100);
        match.AddBuilding(SideId.Orange, TestMatches.OreStation, new Vector3(5f, 0f, 10f));
        EntityId hero = TestTradingHero.Spawn(match, new Vector3(0f, 0f, 0f)).Id;

        Assert.Equal(OrderRejection.DepositNotFree, TestHeroes.Cast(match, hero, AbilitySlot.Support, target: ore).Rejection);
        Credits before = TestLand.CreditsOf(match, SideId.Cyan);
        TestHeroes.MustCast(match, hero, AbilitySlot.Support, target: wood);
        TestLand.RunSeconds(match, 1.5f);

        Assert.Equal(50, TestMatches.GoodsOf(match, SideId.Cyan)[ShippedGoods.Wood]);
        // About 17 cells from the Deposit's edge to the HQ's, at a Credit a piece for each ten.
        Assert.InRange((before - TestLand.CreditsOf(match, SideId.Cyan)).Hundredths, 1500, 1900);

        // Whoever works there too may.
        match.AddBuilding(SideId.Cyan, TestMatches.OreStation, new Vector3(10f, 0f, 5f));
        TestLand.RunSeconds(match, TestTradingHero.CooldownSeconds);
        TestHeroes.MustCast(match, hero, AbilitySlot.Support, target: ore);
    }

    private static float Switch(Match match, EntityId factory, DefinitionId recipe)
    {
        Assert.True(TestMatches.Order(match, SideId.Cyan, MatchOrder.SwitchRecipe(SideId.Cyan, factory, recipe)).Succeeded);
        return match.GetBuilding(factory).AutomaticFactory!.SwitchSecondsLeft;
    }

    private static Match WithPassive(AbilityEffect passive) => TestTradingHero.OnFlatGround(TestTradingHero.Definitions(passive));

    private static Match WithCast(
        AbilityEffect cast, AbilityTargeting targeting = AbilityTargeting.Self, float range = 12f, MatchFormat format = MatchFormat.OneVsOne, System.Func<EconomyRecord, EconomyRecord>? edit = null) =>
        TestTradingHero.OnFlatGround(TestTradingHero.Definitions(cast: cast, targeting: targeting, range: range, edit: edit), format);
}
