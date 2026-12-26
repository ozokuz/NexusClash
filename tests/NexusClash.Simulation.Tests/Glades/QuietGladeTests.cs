using System.Linq;
using NexusClash.Simulation.Buildings;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Economy;
using NexusClash.Simulation.Events.Effects;
using NexusClash.Simulation.Goods;
using NexusClash.Simulation.Matches;
using NexusClash.Simulation.Orders;
using NexusClash.Simulation.People;
using NexusClash.Simulation.Tests.Shared;
using Xunit;

namespace NexusClash.Simulation.Tests.Glades;

/// <summary>What the Choices of the Quiet Glades do to a colony, where that is more than Goods.</summary>
public sealed class QuietGladeTests
{
    private const SideId Cyan = SideId.Cyan;

    /// <summary>The baths are a comfort without anything on a shelf, as long as they are enough for the colony.</summary>
    [Fact]
    public void ABathhouseIsAComfortWhileItIsBigEnough()
    {
        Match match = TestGlades.BeginWith(new("kettle_spring"));
        TestGlades.Answer(match, new("bathhouse"));
        TestMatches.RunTicks(match, TickRate.TicksPerSecond);
        Assert.Contains(match.MoodCausesOf(Cyan), cause => cause.Kind == MoodCauseKind.Baths);

        DefinitionId worker = TestColonies.WorkerOf(match);
        for (int i = 0; i < 40; i++)
        {
            match.SpawnUnit(Cyan, worker, new(-28f + (i % 8), 0f, -20f + (i / 8)));
        }

        TestMatches.RunTicks(match, TickRate.TicksPerSecond);
        Assert.DoesNotContain(match.MoodCausesOf(Cyan), cause => cause.Kind == MoodCauseKind.Baths);
    }

    [Fact]
    public void ASteamPipeMakesPowerWithoutAFire()
    {
        Match match = TestGlades.BeginWith(new("kettle_spring"));
        TestGlades.Answer(match, new("pipe"));
        BuildingState pipe = match.Buildings.Single(building => building.Definition == new DefinitionId("steam_pipe"));
        Assert.Equal((Cyan, true), (pipe.Side, match.MakesPower(pipe)));
    }

    /// <summary>Whoever digs the merchant out is brought Instruments again and again, straight into the HQ, for as long as the match goes on.</summary>
    [Fact]
    public void AMerchantComesBackAgainAndAgain()
    {
        Match match = TestGlades.BeginWith(new("stuck_merchant"));
        TestGlades.Answer(match, new("dig_out"));
        DeliverGoods brought = Assert.IsType<DeliverGoods>(match.ContentOf(match.Glades[0]).Find(new("dig_out"))!.Effects[0]);
        EntityId hq = TestColonies.HqOf(match);
        int before = TestColonies.In(match, hq, StoreRole.Depot)[brought.Good];
        TestMatches.RunTicks(match, (brought.EverySeconds * 2 * TickRate.TicksPerSecond) + 1);
        Assert.Equal(before + (2 * brought.Amount), TestColonies.In(match, hq, StoreRole.Depot)[brought.Good]);
        Assert.Null(match.FindGoodsError());
    }

    /// <summary>In Short Economy the one who dug it out buys cheaper, and the one who unloaded it dearer; what was bought cheaper isn't sold on with a gain.</summary>
    [Theory]
    [InlineData("dig_out", true)]
    [InlineData("unload", false)]
    public void AMerchantChangesWhatYouPay(string choice, bool isCheaper)
    {
        Match match = TestGlades.BeginShort(new("stuck_merchant"));
        TestGlades.AnswerShort(match, Cyan, new(choice));
        Credits plain = match.Market!.CostOf(ShippedGoods.Ore, 10);
        Credits before = match.BooksOf(Cyan)!.Credits;
        Assert.Equal(OrderRejection.None, TestEconomy.Buy(match, ShippedGoods.Ore, 10));
        Credits paid = before - match.BooksOf(Cyan)!.Credits;
        Assert.Equal((isCheaper, !isCheaper), (paid < plain, paid > plain));
        Assert.Equal(OrderRejection.None, TestEconomy.Sell(match, ShippedGoods.Ore, 10));
        Assert.True(match.BooksOf(Cyan)!.Credits <= before);
    }
}
