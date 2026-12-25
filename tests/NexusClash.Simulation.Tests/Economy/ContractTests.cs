using System.Collections.Generic;
using System.Linq;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Economy;
using NexusClash.Simulation.Goods;
using NexusClash.Simulation.Matches;
using NexusClash.Simulation.Orders;
using NexusClash.Simulation.Tests.Shared;
using Xunit;

namespace NexusClash.Simulation.Tests.Economy;

/// <summary>The contract board: what it offers, and what a signature binds a Side to.</summary>
public sealed class ContractTests
{
    /// <summary>With the shared production buildings on offer too: what only another Match mode's recipes make, or a Raw resource this Map hasn't, is for nobody.</summary>
    [Fact]
    public void ASideMakesWhatTheRecipesOfItsModeGiveOnThisMap()
    {
        MatchDefinitions shipped = ShippedDefinitions.Create();
        MatchModeRecord mode = shipped.Modes.Single(each => each.Id == new DefinitionId("short_economy"));
        mode = mode with { Buildings = [.. mode.Buildings, new("sawmill"), new("toolmaker"), new("glassworks"), new("steelworks")] };
        DefinitionId[] raw = [ShippedGoods.Wood, ShippedGoods.Ore, ShippedGoods.Crystal];
        MatchDefinitions held = shipped.With(modes: [.. shipped.Modes.Select(each => each.Id == mode.Id ? mode : each)])
            .PlayedIn(mode).ReachableBy([], raw, mode.Id);

        HashSet<DefinitionId> made = MakeableGoods.Of(held, held.Factions[0], raw.ToHashSet());

        Assert.Superset(new HashSet<DefinitionId> { new("planks"), new("tools"), ShippedGoods.Metal }, made);
        Assert.DoesNotContain(new DefinitionId("glass"), made);
        Assert.DoesNotContain(new DefinitionId("steel"), made);
        Assert.DoesNotContain(new DefinitionId("sawdust"), made);
        Assert.False(held.Factions[0].CanPlace(new DefinitionId("steelworks")));
    }

    [Fact]
    public void TheBoardOnlyAsksForWhatEverySideCanMakeAndForAboutTheSameWorth()
    {
        HashSet<DefinitionId> asked = [];
        for (int seed = 1; seed <= 12; seed++)
        {
            Match match = TestDeals.OnFlatGround(seed);
            Assert.Empty(match.Contracts);
            TestLand.RunSeconds(match, TestDeals.Contracts.OpensAtSeconds + 1);

            // Long enough for every first offer to make way for another.
            for (int turn = 0; turn < 5; turn++)
            {
                Assert.Equal(TestDeals.Contracts.Offers, match.Contracts.Count);
                foreach (Contract offer in match.Contracts)
                {
                    int price = match.Definitions.GetGood(offer.Good).Price;
                    asked.Add(offer.Good);
                    Assert.InRange(offer.Amount * price, TestDeals.Contracts.LeastWorth, TestDeals.Contracts.MostWorth);
                    Assert.True(offer.Each > Credits.Of(price), $"{offer} pays no more than the Market.");
                    Assert.True(offer.DueAt > match.Tick);
                }

                TestLand.RunSeconds(match, 8);
            }
        }

        // Crystal lies on the Map, but nobody has a Station for it; Metal has no price.
        Assert.Equal([ShippedGoods.Ore, ShippedGoods.Wood], asked.OrderBy(good => good.Value));
    }

    /// <summary>One piece of a very dear Good may be worth more than any contract, and two of another more than the most, though one is less than the least.</summary>
    [Fact]
    public void AGoodThatComesInNoFittingAmountIsNeverAskedFor()
    {
        foreach (int price in new[] { TestDeals.Contracts.MostWorth + 1, TestDeals.Contracts.LeastWorth - 1 })
        {
            MatchDefinitions definitions = TestDeals.Definitions();
            definitions = definitions.With(goods: [.. definitions.Goods.Select(good => good.Id == ShippedGoods.Ore ? good with { Price = price } : good)]);
            for (int seed = 1; seed <= 12; seed++)
            {
                Match match = TestDeals.OnFlatGround(seed, definitions: definitions);
                TestLand.RunSeconds(match, TestDeals.Contracts.OpensAtSeconds + 1);
                Assert.All(match.Contracts, offer => Assert.Equal(ShippedGoods.Wood, offer.Good));
            }
        }
    }

    [Fact]
    public void ASideKeepsItsOneContractByHandingOverTheGoods()
    {
        Match match = TestDeals.OnFlatGround();
        TestMatches.SetGoods(match, SideId.Cyan, []);
        Contract contract = TestDeals.Sign(match);
        Contract other = match.Contracts.First(each => each.Side == null);

        Assert.Equal(OrderRejection.HasContract, Give(match, MatchOrder.SignContract(SideId.Cyan, other.Id)));
        Assert.Equal(OrderRejection.ContractGone, Give(match, MatchOrder.SignContract(SideId.Orange, contract.Id)));
        Assert.Equal(OrderRejection.NoContract, Give(match, MatchOrder.DeliverContract(SideId.Orange)));
        Assert.Equal(OrderRejection.NotEnoughGoods, Give(match, MatchOrder.DeliverContract(SideId.Cyan)));

        match.Goods.Deposit(SideId.Cyan, GoodsContext.SideWide, contract.Good, contract.Amount + 3);
        Credits before = TestLand.CreditsOf(match, SideId.Cyan);
        Assert.Equal(OrderRejection.None, Give(match, MatchOrder.DeliverContract(SideId.Cyan)));

        Assert.Equal(before + contract.Pays, TestLand.CreditsOf(match, SideId.Cyan));
        Assert.Equal(3, match.Goods.Available(SideId.Cyan, GoodsContext.SideWide, contract.Good));
        Assert.Null(match.ContractOf(SideId.Cyan));
        Assert.Equal(OrderRejection.None, Give(match, MatchOrder.SignContract(SideId.Cyan, other.Id)));
    }

    /// <summary>When it is due the match takes the Goods by itself, or the penalty when even one is missing.</summary>
    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    public void AContractThatIsDuePaysOrCostsThePenaltyEvenIntoDebt(int missing)
    {
        // Without Upkeep and Shelves that drift, only the contract moves Credits.
        Match match = TestDeals.OnFlatGround(definitions: TestDeals.Definitions(economy => economy with { SettlementSeconds = 1000 }));
        Contract contract = TestDeals.Sign(match);
        TestMatches.SetGoods(match, SideId.Cyan, [new GoodAmount(contract.Good, contract.Amount - missing)]);
        match.BooksOf(SideId.Cyan)!.Owe(Credits.Of(490));

        TestMatches.RunTicks(match, (int)(contract.DueAt - match.Tick));
        Assert.Equal(Credits.Of(10), TestLand.CreditsOf(match, SideId.Cyan));
        TestMatches.RunTicks(match, 1);

        Assert.Null(match.ContractOf(SideId.Cyan));
        Assert.Equal(Credits.Of(10) + (missing == 0 ? contract.Pays : default(Credits) - contract.Penalty), TestLand.CreditsOf(match, SideId.Cyan));
        Assert.Equal(missing == 0 ? 0 : contract.Amount - 1, match.Goods.Available(SideId.Cyan, GoodsContext.SideWide, contract.Good));
        Assert.True(missing == 0 || TestLand.CreditsOf(match, SideId.Cyan) < default(Credits));
        TickerEntry news = match.Ticker!.Entries[^1];
        Assert.Equal(missing == 0 ? TickerEntryKind.ContractKept : TickerEntryKind.ContractFailed, news.Kind);
    }

    [Fact]
    public void EveryoneReadsWhoSignedWhatAndTheHashesFollowIt()
    {
        Match match = TestDeals.OnFlatGround();
        Contract contract = TestDeals.Sign(match);

        foreach (SideId? viewer in (SideId?[])[SideId.Cyan, SideId.Orange, null])
        {
            Assert.Equal(match.Contracts, TestDeals.Seen(match, viewer).Market!.Contracts);
            ContractSigned news = Assert.IsType<ContractSigned>(TestDeals.Seen(match, viewer).Market!.Ticker[^1]);
            Assert.Equal((SideId.Cyan, contract.Good, contract.Amount), (news.Side, news.Good, news.Amount));
        }
    }

    private static OrderRejection Give(Match match, MatchOrder order) => TestMatches.Order(match, order.Side, order).Rejection;
}
