using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using NexusClash.Simulation.Bot;
using NexusClash.Simulation.Bot.Business;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Economy;
using NexusClash.Simulation.Matches;
using NexusClash.Simulation.Orders;
using NexusClash.Simulation.Runner;
using NexusClash.Simulation.Tests.Shared;
using Xunit;

namespace NexusClash.Simulation.Tests.Bot;

/// <summary>What Bots do with Schemes, Tells, shocks and Patents in Short Economy.</summary>
public sealed class SchemingBotTests
{
    private static readonly DefinitionId _shortage = new("false_shortage");

    [Theory]
    [InlineData(0, 0, 0)]
    [InlineData(500, 1, 7)]
    [InlineData(1000, 8, 8)]
    public void ABotFindsAsManyTellsAsItsCharacterSays(int perMille, int least, int most)
    {
        (Match match, MatchRunner runner) = Start(character => character with { TellPerMille = perMille, MostSchemes = 0 }, bots: SideId.Cyan);
        for (int good = 0; good < 8; good++)
        {
            match.GiveScheme(SideId.Orange, _shortage);
            Assert.Equal(OrderRejection.None, TestMatches.Order(match, SideId.Orange, MatchOrder.PlaySchemeOnGood(SideId.Orange, _shortage, good)).Rejection);
        }

        runner.Run(44 * TickRate.TicksPerSecond);

        int found = match.SchemeHits.Count(hit => hit.IsExposed);
        Assert.InRange(found, least, most);
    }

    /// <summary>A false price counts for a Bot until it has had the time to think about it, and not after that.</summary>
    [Fact]
    public void ABotPlansWithAFalsePriceUntilItDoubtsIt()
    {
        Match match = TestMarketSchemes.OnFlatGround();
        BusinessWorld desk = TestBots.DeskOf(match, SideId.Cyan);
        Doubts doubts = new(MatchRandom.ForBot(1, SideId.Cyan), desk.Outlook, new Stash());
        int ore = desk.Outlook.IndexOf(ShippedGoods.Ore);
        double before = LookFor(1);
        Assert.Equal(OrderRejection.None, TestMarketSchemes.PlayOn(match, SideId.Orange, TestMarketSchemes.Dearer, ShippedGoods.Ore));

        double believed = LookFor(desk.Rules.DoubtLeastSeconds - 2);
        double doubted = LookFor(desk.Rules.DoubtMostSeconds);

        Assert.True(believed > before * 1.05d, $"{before} {believed}");
        Assert.True(doubted < before + ((believed - before) * 0.5d), $"{before} {believed} {doubted}");

        double LookFor(int seconds)
        {
            for (int half = 0; half < seconds * 2; half++)
            {
                TestMatches.RunTicks(match, TickRate.TicksPerSecond / 2);
                BusinessWorld next = TestBots.DeskOf(match, SideId.Cyan, desk.Outlook);
                desk.Outlook.Look();
                doubts.Tick(next);
            }

            return desk.Outlook.PriceAt(ore, 0d);
        }
    }

    [Fact]
    public void ABotPlaysTheSchemeItHoldsWhereItIsWorthMost()
    {
        (Match match, MatchRunner runner) = Start(character => character with { SchemeNervePerMille = 1000, ShockCredits = 200 }, bots: SideId.Cyan);
        match.GiveScheme(SideId.Cyan, _shortage);
        TestMatches.SetGoods(match, SideId.Cyan, ShippedGoods.Of(metal: 45));

        runner.Run(4 * TickRate.TicksPerSecond);

        Assert.Equal(ShippedGoods.Metal, Assert.Single(match.SchemeHits).Target.Good);
        Assert.Equal(SideId.Cyan, match.SchemeHits[0].Sender);
    }

    /// <summary>What an Inspector would find is better used before it comes, and otherwise the Bot would have waited for a better moment.</summary>
    [Fact]
    public void ABotPlaysWhatItHoldsBeforeTheInspectorComes()
    {
        DefinitionId books = new("leaked_books");
        (Match match, MatchRunner runner) = Start(character => character with { SchemeNervePerMille = 100 }, bots: SideId.Cyan);
        match.GiveScheme(SideId.Cyan, books);
        runner.Run(20 * TickRate.TicksPerSecond);
        Assert.Contains(books, match.BackMarket!.PocketOf(SideId.Cyan).Select(held => held.Scheme));

        match.GiveScheme(SideId.Orange, new("inspector"));
        Assert.Equal(OrderRejection.None, TestMatches.Order(match, SideId.Orange, MatchOrder.PlaySchemeOnSide(SideId.Orange, new("inspector"), SideId.Cyan)).Rejection);
        runner.Run(10 * TickRate.TicksPerSecond);

        Assert.Empty(match.BackMarket.PocketOf(SideId.Cyan));
    }

    /// <summary>With Shares of it that cheap, the rival who holds three would soon have six.</summary>
    [Fact]
    public void ABotOpensItsBooksToEndARumourThatHelpsABuyout()
    {
        (Match match, MatchRunner runner) = Start(bots: SideId.Cyan);
        match.BooksOf(SideId.Orange)!.Receive(Credits.Of(100_000));
        for (int share = 0; share < 3; share++)
        {
            TestMatches.RunUntil(match, () => match.ShareWaitOf(SideId.Orange, SideId.Cyan) == 0, 60);
            Assert.Equal(OrderRejection.None, TestShares.Buy(match, SideId.Orange, SideId.Cyan));
        }

        Assert.Equal(OrderRejection.None, TestMarketSchemes.PlayOn(match, SideId.Orange, new("planted_rumour"), SideId.Cyan));
        runner.Run(8 * TickRate.TicksPerSecond);

        Assert.True(match.HasOpenBooks(SideId.Cyan));
    }

    /// <summary>Its Wood stands still in the rain unless it is covered, and by then the Bot lives on Wood.</summary>
    [Fact]
    public void ABotCoversWhatAShockWouldStop()
    {
        (Match match, MatchRunner runner) = Start(economy: economy => economy with { Shocks = economy.Shocks! with { HardPerMille = 1000, Times = economy.Shocks.Times with { FirstAtSeconds = 180, NoticeSeconds = 60 } } }, bots: SideId.Cyan);

        while (match.Shock == null)
        {
            runner.Step();
        }

        CardInPlay cover = match.CardsInPlay.First(card => card.Card == match.Mode.Economy!.Shocks!.Cover.Id);
        Assert.Equal(SideId.Cyan, match.GetBuilding(cover.Target.Building).Side);
    }

    /// <summary>However rich the rival, the Bot lets it have the lot once that costs more than it is worth, and until then it takes a while for every bid.</summary>
    [Fact]
    public void ABotBidsUpToWhatALotIsWorthToIt()
    {
        (Match match, MatchRunner runner) = Start(economy: economy => WithOneLot(economy, "double_entry"), bots: SideId.Cyan);
        match.BooksOf(SideId.Orange)!.Receive(Credits.Of(100_000));
        match.BooksOf(SideId.Cyan)!.Receive(Credits.Of(20_000));
        while (match.AuctionHouse!.Current == null)
        {
            runner.Step();
        }

        int bids = 0;
        long topped = match.Tick;
        List<long> took = [];
        SideId? leader = null;
        while (match.AuctionHouse.Current is Auction auction)
        {
            if (auction.Leader == SideId.Cyan && leader != SideId.Cyan)
            {
                bids++;
                took.Add(match.Tick - topped);
                Assert.Equal(OrderRejection.None, TestPatents.Bid(match, SideId.Orange));
                topped = match.Tick;
            }

            leader = match.AuctionHouse.Current?.Leader;
            runner.Step();
        }

        Assert.InRange(bids, 1, 50);
        Assert.All(took, ticks => Assert.InRange(ticks, TickRate.TicksPerSecond, match.Mode.Economy!.Patents!.BidSeconds * TickRate.TicksPerSecond));
        Assert.Equal(SideId.Orange, Assert.Single(match.AuctionHouse.Patents).Owner);
    }

    /// <summary>A Bot never folds up a building, and the Clankers have no crews in their factories.</summary>
    [Theory]
    [InlineData("folding_walls")]
    [InlineData("self_winding_engine")]
    public void ABotLetsALotGoThatItHasNoUseFor(string patent)
    {
        (Match match, MatchRunner runner) = Start(economy: economy => WithOneLot(economy, patent), bots: SideId.Cyan);

        runner.Run(120 * TickRate.TicksPerSecond);

        Assert.Empty(match.AuctionHouse!.Patents);
    }

    /// <summary>Four Patents do nothing until their owner has chosen something.</summary>
    [Fact]
    public void ABotMakesTheChoicesItsPatentsAskFor()
    {
        Match match = BotMatches.CreateMatch(5, catalogue: TestBots.Definitions(), mode: TestBots.Mode, factions: [new("clankers"), new("elarans")]);
        MatchRunner runner = new(match, [TestBots.Bot(SideId.Cyan), TestBots.Bot(SideId.Orange)], record: false);
        runner.Run(3 * 60 * TickRate.TicksPerSecond);
        Vector3 beside = match.Buildings.First(building => building.Side == SideId.Orange).Position + new Vector3(-12f, 0f, 12f);
        EntityId smelter = match.AddBuilding(SideId.Orange, new("smelter"), beside);
        foreach (string patent in (string[])["makers_mark", "good_enough", "self_winding_engine"])
        {
            match.GivePatent(new(patent), SideId.Orange);
        }

        // It names no brand before somebody of its own saw what its rival makes.
        CardInPlay Of(string patent) => match.CardsInPlay.Single(card => card.Card == new DefinitionId(patent));
        for (int seconds = 0; seconds < 120 && (Of("makers_mark").Named == null || Of("self_winding_engine").Chosen.Count == 0); seconds++)
        {
            runner.Run(TickRate.TicksPerSecond);
        }

        DefinitionId brand = Of("makers_mark").Named!.Value;
        Assert.Contains(match.Buildings, building => building.Side == SideId.Cyan && match.Definitions.RecipesOf(building.Definition).Any(recipe => recipe.Outputs[brand] > 0));
        Assert.NotNull(Of("good_enough").Named);
        Assert.Equal(smelter, Assert.Single(Of("self_winding_engine").Chosen));
    }

    private static EconomyRecord WithOneLot(EconomyRecord economy, string patent) =>
        economy with { Patents = economy.Patents! with { Lots = [new LotRecord(60, LotKind.Patent)], Catalogue = [economy.Patents.Find(new(patent))!] } };

    private static (Match Match, MatchRunner Runner) Start(
        Func<BotCharacterRecord, BotCharacterRecord>? character = null, Func<EconomyRecord, EconomyRecord>? economy = null, params SideId[] bots)
    {
        Match match = BotMatches.CreateMatch(5, catalogue: TestBots.Definitions(character, economy), mode: TestBots.Mode);
        return (match, new MatchRunner(match, [.. bots.Select(TestBots.Bot)], record: false));
    }
}
