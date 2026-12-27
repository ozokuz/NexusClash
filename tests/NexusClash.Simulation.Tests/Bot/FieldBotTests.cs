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
using NexusClash.Simulation.Tests.Shared.Scenarios;
using NexusClash.Simulation.Units;
using NexusClash.Simulation.Views;
using NexusClash.Simulation.Weather;
using Xunit;
using static NexusClash.Simulation.Tests.Bot.FieldBotStage;

namespace NexusClash.Simulation.Tests.Bot;

/// <summary>What Bots do beyond their base in Long Combined: Glades, Map events and neutral peoples.</summary>
public sealed class FieldBotTests
{
    private const SideId Cyan = SideId.Cyan;

    [Fact]
    public void ACrewOpensAGladePutsUpACampAndAnswers()
    {
        (Match match, MatchRunner runner, _) = InGlades(TestGlades.WarmStove, Hard);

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

    /// <summary>A Bot reckons with the same times as the card shows, and with a Prize only until somebody has it. A tenant that is dealt with costs nobody anything, and creatures go after any answer.</summary>
    [Theory]
    [InlineData("two_dead", "walk_them_home")]
    [InlineData("weaver_above", "read")]
    public void ABotReckonsWithWhatIsLeftOfTheParts(string tenant, string choice)
    {
        Match match = TestPerils.Closed("star_floor");
        match.StageGlade(match.Glades[0].Id, new("star_floor"), new() { Twist = new("moved_in"), Tenant = new(tenant), Ground = new("crystal_and_water"), Prize = new("field_notes") });
        TestGlades.CutIn(match, Cyan, TestGlades.Workers(match, Cyan, 1));
        GladeChoiceRecord slow = AsShown("read");
        int gifts = Gifts();

        (EntityId camp, _) = TestPerils.Begin(match, choice, 3);
        TestPerils.WaitForAnswer(match, choice, 200f);
        Assert.True(slow.Seconds > AsShown("read").Seconds);
        Assert.Equal(choice == "read" ? gifts - 1 : gifts, Gifts());

        if (choice != "read")
        {
            Assert.Equal(OrderRejection.None, TestGlades.Choose(match, Cyan, camp, new("read")));
            TestGlades.Crew(match, Cyan, camp, TestGlades.Workers(match, Cyan, 2));
            TestPerils.WaitForAnswer(match, "read", 300f);
            Assert.Equal(gifts - 1, Gifts());
        }

        GladeRecord Known() => GladeGuess.ContentOf(TestPerils.Inside(match), match.Mode.Glades!, ShippedElarans.Id);
        int Gifts() => Known().Find(new("read"))!.Effects.Count(effect => effect is GiveKnowledge);
        GladeChoiceRecord AsShown(string id)
        {
            GladeChoiceRecord known = Known().Find(new(id))!;
            Assert.Equal(TestPerils.Inside(match).Choices.Single(each => each.Id == known.Id).Seconds, known.Seconds);
            return known;
        }
    }

    /// <summary>The Cover grows shut behind the crew in its Camp: it gives its answer and cuts its way out.</summary>
    [Fact]
    public void ACrewThatIsShutInCutsItsWayOut()
    {
        (Match match, MatchRunner runner, _) = InGlades(TestGlades.WarmStove, Hard, "modes.long_combined.Glades.Parts.Twists.it_closes.ClosesAfterSeconds=20");
        match.StageGlade(match.Glades[0].Id, TestGlades.WarmStove, new() { Twist = new("it_closes") });

        Assert.True(Until(runner, () => match.Glades[0].IsOpen && match.Glades[0].Cuts.Count == 0, 400f), "It never closed.");
        Assert.Contains(match.Units, IsInside);
        Assert.True(Until(runner, () => match.Glades[0].IsOver, 300f), "The Bot never answered.");
        Assert.True(Until(runner, () => !match.Units.Any(IsInside), 300f), "Somebody is shut in.");

        bool IsInside(UnitState unit) => unit.Side == Cyan && match.Glades[0].Screen.IsInsideAt(unit.Position);
    }

    /// <summary>A rival is ahead with an answer there. A Bot that trusts offers to give it together, and stays with it.</summary>
    [Fact]
    public void ABotThatIsBehindOffersToShare()
    {
        (Match match, MatchRunner runner, ListeningBot bot) = InGlades(TestGlades.WarmStove, Hard, "modes.long_combined.FieldBot.Levels.hard.Daring.TrustPerMille=1000", "modes.long_combined.Glades.Catalogue.warm_stove.Choices.move_in.Crew=20");
        Assert.True(Until(runner, () => match.Buildings.Any(each => each.Side == Cyan && each.Definition == TestGlades.Camp && each.IsOperational), 400f));
        EntityId theirs = TestGlades.AddCamp(match, SideId.Orange);
        Assert.Equal(OrderRejection.None, TestGlades.Choose(match, SideId.Orange, theirs, TestGlades.Strip));
        EntityId[] crew = [.. Enumerable.Range(0, 4).Select(i => match.SpawnUnit(SideId.Orange, TestColonies.WorkerOf(match), match.GetBuilding(theirs).Position + new Vector3(2f, 0f, i - 2f)))];
        Assert.True(TestMatches.Order(match, SideId.Orange, MatchOrder.ForUnits(MatchOrderKind.Crew, SideId.Orange, crew, theirs)).Succeeded);

        Assert.True(Until(runner, () => bot.Gave(MatchOrderKind.MakeOffer), 60f), "It never asked.");
        Assert.Equal(OrderRejection.None, TestMatches.Order(match, SideId.Orange, MatchOrder.AnswerOffer(SideId.Orange, match.Dealings!.Cards[0].Id, isYes: true)).Rejection);
        Assert.True(Until(runner, () => match.Glades[0].Answers.Count > 0, 200f));
        GladeAnswer given = match.Glades[0].Answers[0];
        Assert.Contains(Cyan, new SideId?[] { given.Side, given.Partner });
    }

    /// <summary>The Host's settings are for everybody to read: where no Glade is worse than quiet, one whose stones nobody has seen is quiet as well.</summary>
    [Fact]
    public void ACarefulBotCountsOnWhatTheSettingsLeaveOut()
    {
        Match match = TestColonies.BeginWith(all => all);
        GladesRecord all = match.Mode.Glades!;
        GladesRecord quiet = all.With(GladeDangers.OnlyQuiet);
        GladeView unseen = new(new EntityId(1), Vector3.Zero, 14, 3, TestGlades.Thicket, Danger: null, Sign: null, Content: null, Gone: [], IsOpen: false);
        BotDaringRecord careful = new() { MostDanger = GladeDanger.Quiet };

        Assert.False(GladeGuess.Dares(unseen, all, careful));
        Assert.True(GladeGuess.Dares(unseen, quiet, careful));
        Assert.All(GladeGuess.ContentsOf(unseen, quiet, match.Definitions.Environments[0].Id, MatchFormat.OneVsOne, careful, TestFactions.Clankers), glade => Assert.Equal(GladeDanger.Quiet, glade.Danger));
    }

    /// <summary>The same Glade from outside: until it is open a Bot does the same, whatever lies in it.</summary>
    [Fact]
    public void ABotKnowsNoMoreOfAGladeThanItsSide()
    {
        (Match stove, MatchRunner first, ListeningBot one) = InGlades(TestGlades.WarmStove, Hard);
        (Match spring, MatchRunner second, ListeningBot other) = InGlades(new("kettle_spring"), Hard);
        stove.StageGlade(stove.Glades[0].Id, TestGlades.WarmStove, new() { Twist = new("moved_in"), Tenant = new("two_dead"), Prize = new("field_notes") });
        spring.StageGlade(spring.Glades[0].Id, new("kettle_spring"), new() { Twist = new("it_closes"), Prize = new("lost_worker") });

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
        (Match match, MatchRunner runner, ListeningBot bot) = InGlades(TestGlades.WarmStove, Hard);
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
        ListeningBot bot = new(new MatchBot(Cyan, character: Hard));

        new MatchRunner(match, [bot], record: false).Run(60 * TickRate.TicksPerSecond);

        Assert.Equal(goes, bot.Gave(MatchOrderKind.AttendEvent));
    }

    /// <summary>A rival has fed the machine and waits for its answer. A Bot that deceives puts stone into it when nothing is left of the event afterwards, and an honest one never does.</summary>
    [Theory]
    [InlineData("easy", false)]
    [InlineData("hard", true)]
    public void ABotThatDeceivesJamsTheMachine(string level, bool jams)
    {
        FeedMachine machine = new(new GoodAmount(TestLongEvents.Planks, 3), PerTrip: 5, AnswerSeconds: 60, new GoodAmount(TestColonies.Stone, 5), JamSeconds: 60, JamRenown: 0, KnowledgePercent: 75);
        Match match = TestLongEvents.Begin(TestLongEvents.With(TestLongEvents.Of(machine) with { RoughWorth = 2000 }), with: all => all.With(modes: [.. all.Modes.Select(Deceitful)]));
        match.StageTier(SideId.Cyan, LongTiers.Settlement);
        match.StageTier(SideId.Orange, LongTiers.Outpost);
        TestLongEvents.Call(match);
        TestLongEvents.Units(match, Cyan, 12, TestLongEvents.HomeOf(Cyan) + new Vector3(5f, 0f, -5f));
        TestLongEvents.Depot(match, Cyan, TestLongEvents.HomeOf(Cyan) + new Vector3(0f, 0f, 9f), new GoodAmount(TestColonies.Stone, 60));
        TestLongEvents.Depot(match, SideId.Orange, TestLongEvents.Middle + new Vector3(12f, 0f, 9f), new GoodAmount(TestLongEvents.Planks, 1));
        EntityId[] rival = TestLongEvents.Units(match, SideId.Orange, 1, TestLongEvents.Middle + new Vector3(10f, 0f, 9f));
        Assert.Equal(OrderRejection.None, TestLongEvents.Deliver(match, SideId.Orange, TestLongEvents.Planks, rival));
        ListeningBot bot = new(new MatchBot(Cyan, character: new(level)));

        new MatchRunner(match, [bot], record: false).Run(110 * TickRate.TicksPerSecond);

        Assert.Equal(jams, bot.Orders.Any(each => each.Order is { Kind: MatchOrderKind.DeliverToEvent, Definition: DefinitionId good } && good == TestColonies.Stone));

        static MatchModeRecord Deceitful(MatchModeRecord mode) => mode.FieldBot == null ? mode : mode with
        {
            FieldBot = mode.FieldBot with { FirstSeconds = 5, Levels = [.. mode.FieldBot.Levels.Select(each => each with { Daring = each.Daring with { DeceitPerMille = each.Daring.DeceitPerMille > 0 ? 1000 : 0 } })] },
        };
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
}
