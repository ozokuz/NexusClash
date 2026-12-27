using System.Linq;
using System.Numerics;
using NexusClash.Simulation.Bot;
using NexusClash.Simulation.Buildings;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Events.Contests;
using NexusClash.Simulation.Events;
using NexusClash.Simulation.Events.Effects;
using NexusClash.Simulation.Glades;
using NexusClash.Simulation.Glades.Ruins;
using NexusClash.Simulation.Goods;
using NexusClash.Simulation.Matches;
using NexusClash.Simulation.Orders;
using NexusClash.Simulation.Runner;
using NexusClash.Simulation.Tests.Glades.Perils;
using NexusClash.Simulation.Tests.Shared;
using NexusClash.Simulation.Views;
using Xunit;
using static NexusClash.Simulation.Tests.Bot.FieldBotStage;

namespace NexusClash.Simulation.Tests.Bot;

/// <summary>What Bots do with what they have from Glades: Relics, and Ruins on emptied ones.</summary>
public sealed class FieldBotRelicTests
{
    private const SideId Cyan = SideId.Cyan;
    private static readonly DefinitionId _coat = new("empty_coat");
    private static readonly DefinitionId _hour = new("slow_hour");

    /// <summary>Its carrier dies on the way. Nobody waits until the Bot looks at it again some time.</summary>
    [Fact]
    public void ARelicIsFetchedAgainWhenItsCarrierDied()
    {
        (Match match, MatchRunner runner, _) = WithRelic(_hour);
        EntityId carrier = EntityId.None;
        Assert.True(Until(runner, () => !(carrier = TheRelic(match).Carrier).IsNone, 60f), "Nobody ever went for it.");
        match.Submit(Cyan, MatchOrder.DebugDestroy(Cyan, carrier));
        runner.Run(2);
        Assert.True(TheRelic(match).Carrier.IsNone);

        Assert.True(Until(runner, () => TheRelic(match) is { IsAtWork: true, Side: Cyan }, 90f), "It lies there still.");
    }

    /// <summary>One that does the work of a whole crew goes where a crew is missing, and not to the HQ.</summary>
    [Fact]
    public void ARelicThatWorksAloneGoesWhereACrewIsMissing()
    {
        (Match match, MatchRunner runner, _) = WithRelic(_coat);
        EntityId mill = match.AddBuilding(Cyan, TestColonies.Sawmill, match.GetBuilding(TestColonies.HqOf(match)).Position + new Vector3(0f, 0f, -10f));

        Assert.True(Until(runner, () => TheRelic(match).At == mill, 200f), "It works nowhere.");
    }

    /// <summary>Four attack the HQ and its two fighters are far away: time stops where the attackers stand.</summary>
    [Fact]
    public void TimeStopsBeforeAnHqThatWouldFall()
    {
        (Match match, MatchRunner runner, ListeningBot bot) = WithRelic(_hour);
        Assert.True(Until(runner, () => TheRelic(match).IsAtWork, 120f));
        Assert.False(bot.Gave(MatchOrderKind.UseRelic));
        Vector3 hq = match.GetBuilding(TestColonies.HqOf(match)).Position;
        EntityId[] attackers = [.. Enumerable.Range(0, 4).Select(i => match.SpawnUnit(SideId.Orange, TestPerils.Guard, hq + new Vector3(8f, 0f, i - 2f)))];
        TestMatches.Order(match, SideId.Orange, MatchOrder.ForUnits(MatchOrderKind.Attack, SideId.Orange, attackers, TestColonies.HqOf(match)));
        match.SpawnUnit(Cyan, TestPerils.Guard, hq + new Vector3(35f, 0f, 0f));
        match.SpawnUnit(Cyan, TestPerils.Guard, hq + new Vector3(35f, 0f, 2f));

        Assert.True(Until(runner, () => bot.Gave(MatchOrderKind.UseRelic), 20f), "It looked on.");
        Assert.True(Vector3.Distance(bot.Orders.First(each => each.Order.Kind == MatchOrderKind.UseRelic).Order.Point, hq) < 15f);
    }

    /// <summary>It builds what pays where a Glade was emptied, and somebody fetches what that gives.</summary>
    [Fact]
    public void ABotBuildsOnAnEmptiedGladeAndFetchesWhatItGives()
    {
        Match match = Emptied(TestColonies.Begin(changes: "modes.long_combined.FieldBot.FirstSeconds=5"));
        match.StageTechnologies(Cyan, new DefinitionId("waking_the_ruins"));
        (MatchRunner runner, ListeningBot bot) = Play(match, Hard);

        Assert.True(Until(runner, () => match.Buildings.Any(building => building.IsOperational && match.Definitions.GetBuilding(building.Definition).Ruin is Rebuilt), 300f), "It built nothing.");
        Assert.True(Until(runner, () => bot.Orders.Any(each => each.Order.Kind == MatchOrderKind.Carry && each.Order.Units.Count == 1), 200f), "Nobody fetches it.");
    }

    /// <summary>In Short Economy a price that stays is worth something to whoever has much to sell: it sells all of that while it lasts.</summary>
    [Fact]
    public void APriceIsHeldWhileMuchIsSold()
    {
        Match match = TestGlades.BeginShort(new("later_clock"));
        TestGlades.AnswerShort(match, Cyan, new("stop"));
        DefinitionId good = match.Market!.Goods[0].Id;
        match.Goods.Deposit(Cyan, GoodsContext.SideWide, good, 400);
        ListeningBot bot = new(new MatchBot(Cyan, character: new("gambler")));

        new MatchRunner(match, [bot], record: false).Run(20 * TickRate.TicksPerSecond);

        (long tick, MatchOrder used) = bot.Orders.First(each => each.Order.Kind == MatchOrderKind.UseRelic);
        Assert.Contains(bot.Orders, each => each.Tick == tick && each.Order.Kind == MatchOrderKind.SellGood && each.Order.Definition == used.Definition);
    }

    private static GladeBurdenView TheRelic(Match match) => Assert.Single(TestPerils.Burdens(match));

    /// <summary>A colony of a Bot with an emptied Glade in which <paramref name="relic"/> lies.</summary>
    private static (Match Match, MatchRunner Runner, ListeningBot Bot) WithRelic(DefinitionId relic)
    {
        Match match = Emptied(TestColonies.Begin(changes: "modes.long_combined.FieldBot.FirstSeconds=5"));
        BurdenRecord record = match.Mode.Glades!.EveryEffect.SelectMany(effect => effect.Burdens).First(burden => burden.Id == relic);
        ((IEventHost)match).HandOutRelic(new ContestResult([new ContestStanding(Cyan, 1, 1)]) { Glade = match.Glades[0] }, new HandOutRelic([record]));
        (MatchRunner runner, ListeningBot bot) = Play(match, Hard);
        return (match, runner, bot);
    }

    private static Match Emptied(Match match)
    {
        match.AddGlade(TestGlades.Middle, TestGlades.WarmStove, TestGlades.Thicket, ring: 2);
        TestGlades.Answer(match, TestGlades.Strip);
        Assert.True(TestMatches.RunUntil(match, () => match.Glades[0].IsOver, 5f));
        return match;
    }
}
