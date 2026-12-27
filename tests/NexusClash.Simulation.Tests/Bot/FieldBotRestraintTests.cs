using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using NexusClash.Simulation.Bot;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Events;
using NexusClash.Simulation.Events.Contests;
using NexusClash.Simulation.Goods;
using NexusClash.Simulation.Matches;
using NexusClash.Simulation.Orders;
using NexusClash.Simulation.Peoples.Wishes;
using NexusClash.Simulation.Runner;
using NexusClash.Simulation.Tests.Shared;
using NexusClash.Simulation.Views;
using Xunit;

namespace NexusClash.Simulation.Tests.Bot;

/// <summary>Where a Bot of Long Combined stops: it leaves nobody behind, sends nobody twice and gives away no more than it can miss. And what it looks at changes nothing.</summary>
public sealed class FieldBotRestraintTests
{
    private const SideId Cyan = SideId.Cyan;
    private static readonly DefinitionId _hard = new("hard");
    private static readonly DefinitionId _bread = new("bread");
    private static readonly DefinitionId _tools = new("tools");

    /// <summary>An easy Bot goes to no Glade with three stones, so nobody at home has any business there: a crew that gets nowhere comes out, and a Camp nobody works at stays unbuilt.</summary>
    [Fact]
    public void NobodyIsLeftInACampAndNobodyFromHomeBuildsOne()
    {
        (Match match, MatchRunner runner, ListeningBot bot) = AtCamp(isFinished: true);
        runner.Run(5 * TickRate.TicksPerSecond);
        Assert.True(bot.Gave(MatchOrderKind.ReleaseCrew));
        Assert.Empty(match.UnitsInside);

        (Match other, MatchRunner building, ListeningBot builder) = AtCamp(isFinished: false);
        building.Run(20 * TickRate.TicksPerSecond);
        EntityId camp = other.Buildings.Single(each => each.Definition == TestGlades.Camp).Id;
        Assert.DoesNotContain(builder.Orders, each => each.Order.Target == camp);
    }

    /// <summary>The way there takes a while, and the Bot thinks again every few seconds.</summary>
    [Fact]
    public void OnlyOneEnvoyGoesToAPeople()
    {
        (Match match, ListeningBot bot, MatchRunner runner) = Courting(TestLongEvents.Planks, new GoodAmount(TestLongEvents.Planks, 80), new GoodAmount(_tools, 40), new GoodAmount(_bread, 40));
        match.StageTechnologies(Cyan, new DefinitionId("envoys"));

        for (int tick = 0; tick < 200 * TickRate.TicksPerSecond && TestPeoples.Seen(match, null).Envoy == null; tick++)
        {
            runner.Step();
        }

        Assert.Equal(Cyan, TestPeoples.Seen(match, null).Envoy?.Side);
        Assert.Single(bot.Orders, each => each.Order.Kind == MatchOrderKind.SendEnvoy);
    }

    [Theory]
    [InlineData(12, false)]
    [InlineData(400, true)]
    public void ABotShortOfFoodGivesNoneAway(int bread, bool gives)
    {
        (Match match, ListeningBot bot, MatchRunner runner) = Courting(_bread, new GoodAmount(_bread, bread));
        TestColonies.Empty(match, TestColonies.HqOf(match));

        runner.Run(60 * TickRate.TicksPerSecond);

        Assert.Equal(gives, bot.Gave(MatchOrderKind.DeliverToEvent));
    }

    /// <summary>Whoever brings most wins, and it takes all it is brought. Both have plenty, and neither goes beyond what winning is worth.</summary>
    [Fact]
    public void TwoBotsDontOutbidEachOtherUntilTheirStoresAreEmpty()
    {
        const int Plenty = 400;
        TendWalker oak = new(TestLongEvents.Rover, [TestLongEvents.Planks], PerTrip: 5, ListenSeconds: 280, Stops: 2, Near: 10f, new("wood"), Radius: 12f, PerMille: 500, new("herbs"), Grove: 2, [new GoodAmount(new("wood"), 200)]);
        Match match = TestLongEvents.Open(TestLongEvents.Of(oak, 300) with { StaysOpen = true, RoughWorkers = 3, RoughWorth = 300 });
        SideId[] sides = [Cyan, SideId.Orange];
        foreach (SideId side in sides)
        {
            Vector3 home = TestLongEvents.HomeOf(side);
            TestLongEvents.Units(match, side, 12, home * 0.85f);
            TestLongEvents.Depot(match, side, home * 0.6f, new GoodAmount(TestLongEvents.Planks, Plenty));
        }

        new MatchRunner(match, [.. sides.Select(side => new MatchBot(side, character: _hard))], record: false).Run(280 * TickRate.TicksPerSecond);

        int[] brought = [.. sides.Select(side => TestLongEvents.Seen<FieldView>(match, null).Sides.FirstOrDefault(each => each.Side == side).Score)];
        int most = 360 / match.Definitions.GetGood(TestLongEvents.Planks).Price;
        Assert.Contains(brought, each => each > 0);
        Assert.All(brought, each => Assert.InRange(each, 0, most + (3 * oak.PerTrip)));
    }

    /// <summary>A Keyframe from the middle of the work goes on as the match did, with the Bot's Orders and without the Bot: neither what it knows nor its looking round is part of the match.</summary>
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void AMatchWithABotAtAGladeOrAnEventGoesOnFromAKeyframe(bool isGlade)
    {
        Func<Match> create = isGlade ? InGlade : AtSeam;
        Match match = create();
        ListeningBot bot = new(new MatchBot(Cyan, character: _hard));
        MatchRunner runner = new(match, [bot], record: false);
        bool IsOut() => match.Units.Any(unit => match.IsAtGlade(unit.Id) || match.IsAtMapEvent(unit.Id));
        for (int tick = 0; tick < 300 * TickRate.TicksPerSecond && !IsOut(); tick++)
        {
            runner.Step();
        }

        Assert.True(IsOut(), "Nobody ever went there.");

        Match restored = create();
        restored.RestoreKeyframe(match.CaptureKeyframe());
        List<ulong> hashes = [];
        for (int tick = 0; tick < 90 * TickRate.TicksPerSecond; tick++)
        {
            runner.Step();
            hashes.Add(match.ComputeStateHash());
        }

        MatchRunner again = new(restored, [new Echo(bot)], record: false);
        foreach (ulong hash in hashes)
        {
            again.Step();
            Assert.True(hash == restored.ComputeStateHash(), $"They part in tick {restored.Tick - 1}.");
        }
    }

    private static Match InGlade()
    {
        Match match = TestColonies.BeginWith(
            all => all.With(modes: [.. all.Modes.Select(mode => mode.Id != TestColonies.Mode ? mode : mode with { FieldBot = mode.FieldBot! with { FirstSeconds = 5 } })]), fogOfWar: true);
        match.AddGlade(TestGlades.Middle, TestGlades.WarmStove, TestGlades.Thicket, ring: 2);
        Settle(match, 8);
        return match;
    }

    private static Match AtSeam()
    {
        CutSeam seam = new(ShippedGoods.Crystal, Pieces: 60, CutSeconds: 2, Heap: 5, BreaksFrom: 40, BreaksTo: 41, QuietSeconds: 10, Yield: 0);
        Match match = TestLongEvents.Open(TestLongEvents.Of(seam) with { RoughWorkers = 3 });
        TestLongEvents.Units(match, Cyan, 12, TestLongEvents.HomeOf(Cyan) + new Vector3(5f, 0f, -5f));
        return match;
    }

    private static void Settle(Match match, int workers)
    {
        EntityId hq = TestColonies.HqOf(match);
        for (int i = 0; i < workers; i++)
        {
            TestColonies.WorkerBeside(match, hq, new Vector3(6.5f, 0f, (i * 1.2f) - 4f));
        }

        EntityId depot = match.AddBuilding(Cyan, TestColonies.Depot, match.GetBuilding(hq).Position + new Vector3(0f, 0f, 9f));
        match.StageGoods(depot, StoreRole.Depot, [new GoodAmount(TestColonies.Planks, 40), new GoodAmount(TestColonies.Stone, 40), new GoodAmount(ShippedGoods.Wood, 40)]);
    }

    /// <summary>A Glade that Cyan opened, with a Camp in it: finished and with two Workers inside who have nothing to do, or only just begun.</summary>
    private static (Match Match, MatchRunner Runner, ListeningBot Bot) AtCamp(bool isFinished)
    {
        Match match = TestGlades.BeginWith(TestGlades.LampMother);
        TestGlades.CutIn(match, Cyan, TestGlades.Workers(match, Cyan, 3));
        Settle(match, 4);
        if (isFinished)
        {
            TestGlades.Crew(match, Cyan, TestGlades.AddCamp(match, Cyan), [.. match.Units.Where(unit => unit.Side == Cyan && Vector3.Distance(unit.Position, TestGlades.Middle) < 14f).Take(2).Select(unit => unit.Id)]);
        }
        else
        {
            match.AddBuilding(Cyan, TestGlades.Camp, TestGlades.Middle + new Vector3(-3f, 0f, 3f), underConstruction: true);
        }

        ListeningBot bot = new(new MatchBot(Cyan, character: new("easy")));
        return (match, new MatchRunner(match, [bot], record: false), bot);
    }

    /// <summary>A hard Bot with twelve Workers and <paramref name="goods"/>, and a people that wants five of <paramref name="wish"/>.</summary>
    private static (Match Match, ListeningBot Bot, MatchRunner Runner) Courting(DefinitionId wish, params GoodAmount[] goods)
    {
        Match match = TestPeoples.Begin(false, TestPeoples.Plain with { Wishes = [new BringGoods([wish], 5, 5)] });
        match.StagePeople(TestPeoples.Plain.Id, TestPeoples.Home);
        TestLongEvents.Units(match, Cyan, 12, TestLongEvents.HomeOf(Cyan) + new Vector3(5f, 0f, -5f));
        TestLongEvents.Depot(match, Cyan, TestLongEvents.HomeOf(Cyan) + new Vector3(0f, 0f, 9f), goods);
        while (match.Tick < match.Mode.FieldBot!.FirstSeconds * TickRate.TicksPerSecond)
        {
            match.Step();
        }

        ListeningBot bot = new(new MatchBot(Cyan, character: _hard));
        return (match, bot, new MatchRunner(match, [bot], record: false));
    }

    /// <summary>Gives the Orders again that <paramref name="bot"/> gave, each in its tick.</summary>
    private sealed class Echo(ListeningBot bot) : IOrderSource
    {
        public void Produce(Match match, MatchOrderPhase phase, IOrderSink sink)
        {
            if (phase != MatchOrderPhase.Bots)
            {
                return;
            }

            foreach ((_, MatchOrder order) in bot.Orders.Where(each => each.Tick == match.Tick))
            {
                Assert.True(sink.Submit(order.Side, order).Applied, $"{order.Kind} is refused in tick {match.Tick}.");
            }
        }
    }
}
