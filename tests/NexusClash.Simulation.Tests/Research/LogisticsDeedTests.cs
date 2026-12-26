using System.Linq;
using System.Numerics;
using NexusClash.Simulation.Carts;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Goods;
using NexusClash.Simulation.Matches;
using NexusClash.Simulation.Orders;
using NexusClash.Simulation.Tests.Shared;
using NexusClash.Simulation.Tests.Shared.Scenarios;
using Xunit;
using static NexusClash.Simulation.Tests.Shared.TestResearch;

namespace NexusClash.Simulation.Tests.Research;

/// <summary>The Breakthroughs of Logistics as they ship: Carts and their loads lost, many different Goods, and a building that is up in no time.</summary>
public sealed class LogisticsDeedTests
{
    [Fact]
    public void ACartHasToBeLoadedToCountWhetherRobbersComeOrItIsDestroyed()
    {
        (Match match, EntityId west, EntityId east, EntityId empty) = TestCarts.TwoDepots();
        Give(match, MatchOrder.DebugDestroy(SideId.Cyan, empty));
        EntityId cart = match.AddCart(SideId.Cyan, west);
        TestCarts.Draw(match, west, east, TestCarts.Wood);
        CartState loaded = TestCarts.CartOf(match, cart);
        Assert.True(TestMatches.RunUntil(match, () => loaded.Load != null && loaded.Position.X > 0f, 60f), TestCarts.Describe(loaded));
        Assert.False(IsBroken(match, "rough_tracks"));

        EntityId raider = match.SpawnUnit(SideId.Orange, match.Definitions.Units.First(unit => unit.Stealing is { GoesBack: false }).Id, loaded.Position + new Vector3(5f, 0f, 3f));
        TestMatches.Order(match, SideId.Orange, MatchOrder.ForUnits(MatchOrderKind.Steal, SideId.Orange, [raider], cart));
        Assert.True(TestMatches.RunUntil(match, () => match.GetUnit(raider).Stolen != null, 20f), TestCarts.Describe(loaded));
        Assert.Equal(1, NoteOf(match, new DefinitionId("convoys")).Progress);

        Give(match, MatchOrder.DebugDestroy(SideId.Cyan, cart));
        Assert.True(IsBroken(match, "rough_tracks"));
    }

    [Fact]
    public void TenDifferentGoodsInTheColonyCountHoweverLittleOfEach()
    {
        Match match = TestColonies.Begin();
        EntityId hq = TestColonies.HqOf(match);
        TestColonies.Empty(match, hq);
        DefinitionId[] goods = [.. new[] { "wood", "planks", "stone", "ore", "coal", "clay", "berries", "herbs", "metal", "tools" }.Select(id => new DefinitionId(id))];
        match.StageGoods(hq, StoreRole.Depot, [.. goods.Take(9).Select(good => new GoodAmount(good, 1))]);
        Run(match, 2);
        Assert.False(IsBroken(match, "common_store"));
        match.StageGoods(hq, StoreRole.Depot, [.. goods.Select(good => new GoodAmount(good, 1))]);
        Run(match, 2);
        Assert.True(IsBroken(match, "common_store"));
    }

    [Theory]
    [InlineData(10, true)]
    [InlineData(180, false)]
    public void ABuildingOfFourGoodsCountsOnlyWhenItIsUpSoonAfterItWasPlaced(int secondsBefore, bool counts)
    {
        Match match = TestColonies.Begin(tier: LongTiers.Capital);
        DefinitionId jeweller = new("jeweller");
        EntityId site = TestMatches.Place(match, SideId.Cyan, jeweller, new Vector3(-10f, 0f, 0f)).Created;
        Run(match, secondsBefore);
        match.StageGoods(site, StoreRole.Site, [.. match.Definitions.GetBuilding(jeweller).Cost]);
        TestOrders.For(match, MatchOrderKind.Build, TestColonies.WorkersOf(match), site);
        Assert.True(TestMatches.RunUntil(match, () => !match.GetBuilding(site).IsUnderConstruction, 100f));
        Assert.Equal(counts, IsBroken(match, "rush_order"));
    }

    private static bool IsBroken(Match match, string technology) => NotesOf(match).Broken.Contains(NumberOf(match, new DefinitionId(technology)));
}
