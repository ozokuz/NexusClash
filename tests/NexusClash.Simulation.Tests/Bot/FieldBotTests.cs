using System;
using System.Linq;
using System.Numerics;
using NexusClash.Simulation.Bot;
using NexusClash.Simulation.Bot.Chances;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Events.Contests;
using NexusClash.Simulation.Events.Effects;
using NexusClash.Simulation.Glades;
using NexusClash.Simulation.Goods;
using NexusClash.Simulation.Matches;
using NexusClash.Simulation.Orders;
using NexusClash.Simulation.Runner;
using NexusClash.Simulation.Tests.Glades.Perils;
using NexusClash.Simulation.Tests.Shared;
using NexusClash.Simulation.Views;
using NexusClash.Simulation.Weather;
using Xunit;

namespace NexusClash.Simulation.Tests.Bot;

/// <summary>What Bots do beyond their base in Long Combined: Glades, Map events and neutral peoples.</summary>
public sealed class FieldBotTests
{
    private const SideId Cyan = SideId.Cyan;
    private static readonly DefinitionId _hard = new("hard");

    [Fact]
    public void ACrewOpensAGladePutsUpACampAndAnswers()
    {
        (Match match, MatchRunner runner, _) = InGlades(TestGlades.WarmStove, _hard);

        Assert.True(Until(runner, () => match.Glades[0].Answers.Count > 0, 400f), "The Bot never answered.");

        Assert.Equal(Cyan, match.Glades[0].Answers[0].Side);
    }

    /// <summary>What moved in, the Prize and the other parts count for a Bot once its Side sees them, and never a Choice only a rival has.</summary>
    [Fact]
    public void ABotJudgesTheWholeGladeWithoutTheChoicesOfOthers()
    {
        Match match = TestPerils.ClosedFor(TestFactions.Clankers, "old_foundry");
        match.StageGlade(match.Glades[0].Id, new("old_foundry"), new() { Twist = new("good_neighbours"), Prize = new("field_notes") });
        TestGlades.CutIn(match, Cyan, TestGlades.Workers(match, Cyan, 3));
        GladeContentView known = TestPerils.Inside(match);

        GladeRecord ours = GladeGuess.ContentOf(known, match.Mode.Glades!, TestFactions.Clankers);
        GladeRecord theirs = GladeGuess.ContentOf(known, match.Mode.Glades!, ShippedElarans.Id);

        Assert.Contains(ours.Choices, choice => choice.Faction == TestFactions.Clankers);
        Assert.DoesNotContain(theirs.Choices, choice => choice.Faction != null);
        Assert.All(theirs.Choices, choice => Assert.Contains(choice.Effects, effect => effect is GiveKnowledge));
    }

    /// <summary>The same Glade from outside: until it is open a Bot does the same, whatever lies in it.</summary>
    [Fact]
    public void ABotKnowsNoMoreOfAGladeThanItsSide()
    {
        (Match stove, MatchRunner first, ListeningBot one) = InGlades(TestGlades.WarmStove, _hard);
        (Match spring, MatchRunner second, ListeningBot other) = InGlades(new("kettle_spring"), _hard);

        Assert.True(Until(first, () => stove.Glades[0].IsOpen, 300f));
        Assert.True(Until(second, () => spring.Glades[0].IsOpen, 300f));

        Assert.Equal(stove.Tick, spring.Tick);
        Assert.Equal(one.Until(stove.Tick), other.Until(stove.Tick));
    }

    [Theory]
    [InlineData("easy", false)]
    [InlineData("hard", true)]
    public void HowMuchDangerABotDaresGoesByItsLevel(string level, bool isOpened)
    {
        (Match match, MatchRunner runner, ListeningBot bot) = InGlades(TestGlades.LampMother, new(level));

        Until(runner, () => match.Glades[0].IsOpen, 300f);

        Assert.Equal((isOpened, isOpened), (match.Glades[0].IsOpen, bot.Gave(MatchOrderKind.OpenGlade)));
    }

    /// <summary>Two fighters come by while the crew works, and there is nobody to fight them.</summary>
    [Fact]
    public void ACrewRunsFromWhatComesAtIt()
    {
        (Match match, MatchRunner runner, ListeningBot bot) = InGlades(TestGlades.WarmStove, _hard);
        Assert.True(Until(runner, () => match.Units.Count(unit => match.IsAtGlade(unit.Id) && Vector3.Distance(unit.Position, TestGlades.Middle) < 12f) > 0 && match.Glades[0].Lanes.Count > 0, 200f));

        DefinitionId fighter = match.Definitions.Units.First(unit => unit is { Weapon: not null, Gathering: null, Hero: null }).Id;
        match.SpawnUnit(SideId.Orange, fighter, TestGlades.Middle + new Vector3(-8f, 0f, 8f));
        match.SpawnUnit(SideId.Orange, fighter, TestGlades.Middle + new Vector3(-9f, 0f, 9f));
        runner.Run(3 * TickRate.TicksPerSecond);

        Assert.DoesNotContain(match.Units, unit => unit.Side == Cyan && match.IsAtGlade(unit.Id));
        Assert.Contains(bot.Orders, each => each.Order.Kind == MatchOrderKind.Move && each.Tick > match.Tick - (3 * TickRate.TicksPerSecond));
    }

    /// <summary>A seam a crew can cut from until it breaks: a Bot goes where it may cut forty pieces, and stays at home where the first cut may be the last.</summary>
    [Theory]
    [InlineData(40, true)]
    [InlineData(1, false)]
    public void ABotGoesToAnEventThatPays(int pieces, bool goes)
    {
        CutSeam seam = new(ShippedGoods.Crystal, Pieces: 60, CutSeconds: 2, Heap: 5, BreaksFrom: pieces, BreaksTo: pieces + 1, QuietSeconds: 10, Yield: 0);
        Match match = TestLongEvents.Open(TestLongEvents.Of(seam) with { RoughWorkers = 3 });
        TestLongEvents.Units(match, Cyan, 12, TestLongEvents.HomeOf(Cyan) + new Vector3(5f, 0f, -5f));
        ListeningBot bot = new(new MatchBot(Cyan, character: _hard));

        new MatchRunner(match, [bot], record: false).Run(60 * TickRate.TicksPerSecond);

        Assert.Equal(goes, bot.Gave(MatchOrderKind.AttendEvent));
    }

    /// <summary>A people that wants five Planks in every cycle: whoever plans for Renown brings them, and flies its flag in the end.</summary>
    [Theory]
    [InlineData("easy", false)]
    [InlineData("hard", true)]
    public void ABotThatWantsRenownPleasesAPeople(string level, bool courts)
    {
        Match match = TestPeoples.Begin(false, TestPeoples.Plain);
        EntityId people = match.StagePeople(TestPeoples.Plain.Id, TestPeoples.Home);
        TestLongEvents.Units(match, Cyan, 8, TestLongEvents.HomeOf(Cyan) + new Vector3(5f, 0f, -5f));
        TestLongEvents.Depot(match, Cyan, TestLongEvents.HomeOf(Cyan) + new Vector3(0f, 0f, 9f), new GoodAmount(TestLongEvents.Planks, 80), new GoodAmount(TestColonies.Stone, 40));
        ListeningBot bot = new(new MatchBot(Cyan, character: new(level)));
        MatchRunner runner = new(match, [bot], record: false);

        for (int cycle = 0; cycle < 4; cycle++)
        {
            Until(runner, () => TestPeoples.Liking(match, Cyan, Cyan).Wishes[0].IsMet, 150f);
            match.StageWeather(WeatherPhase.Storm, 0.2f, match.Weather!.Number);
            runner.Run(TickRate.TicksPerSecond);
        }

        Assert.False(people.IsNone);
        Assert.Equal(courts, bot.Gave(MatchOrderKind.DeliverToEvent));
        Assert.Equal(courts ? Cyan : null, TestPeoples.Seen(match, null).Flag);
    }

    /// <summary>A colony with twelve Workers and enough of everything near a Glade in fog, of which the first Calm has long gone by. Both contents it may have look and sound the same from outside.</summary>
    private static (Match Match, MatchRunner Runner, ListeningBot Bot) InGlades(DefinitionId content, DefinitionId level)
    {
        Match match = TestColonies.BeginWith(
            all => all.With(modes: [.. all.Modes.Select(mode => mode.Id != TestColonies.Mode ? mode : mode with
            {
                Glades = mode.Glades! with { Catalogue = [.. mode.Glades.Catalogue.Select(glade => glade.Danger == GladeDanger.Quiet ? glade with { Sign = new("smoke") } : glade)] },
                FieldBot = mode.FieldBot! with { FirstSeconds = 5 },
            })]),
            fogOfWar: true);
        match.AddGlade(TestGlades.Middle, content, TestGlades.Thicket, ring: 2);
        EntityId hq = TestColonies.HqOf(match);
        for (int i = 0; i < 8; i++)
        {
            TestColonies.WorkerBeside(match, hq, new Vector3(6.5f, 0f, (i * 1.2f) - 4f));
        }

        EntityId depot = match.AddBuilding(Cyan, TestColonies.Depot, match.GetBuilding(hq).Position + new Vector3(0f, 0f, 9f));
        match.StageGoods(depot, StoreRole.Depot, [new GoodAmount(TestColonies.Planks, 40), new GoodAmount(TestColonies.Stone, 40), new GoodAmount(ShippedGoods.Wood, 40)]);
        ListeningBot bot = new(new MatchBot(Cyan, character: level));
        return (match, new MatchRunner(match, [bot], record: false), bot);
    }

    private static bool Until(MatchRunner runner, Func<bool> isSo, float seconds)
    {
        for (int tick = 0; tick < seconds * TickRate.TicksPerSecond && !isSo(); tick++)
        {
            runner.Step();
        }

        return isSo();
    }
}
