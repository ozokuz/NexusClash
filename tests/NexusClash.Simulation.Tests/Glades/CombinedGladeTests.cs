using System.Linq;
using System.Numerics;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Glades;
using NexusClash.Simulation.Goods;
using NexusClash.Simulation.Matches;
using NexusClash.Simulation.Net;
using NexusClash.Simulation.Orders;
using NexusClash.Simulation.Tests.Glades.Perils;
using NexusClash.Simulation.Tests.Shared;
using NexusClash.Simulation.Views;
using NexusClash.Simulation.Weather;
using Xunit;

namespace NexusClash.Simulation.Tests.Glades;

/// <summary>Glades of Long Combined that are put together from the shipped parts: what each Twist changes, what comes with a Choice, and that nobody learns of it before.</summary>
public sealed class CombinedGladeTests
{
    private const SideId Cyan = SideId.Cyan;
    private const SideId Orange = SideId.Orange;
    private static readonly DefinitionId _tracks = new("strange_tracks");
    private static readonly DefinitionId _notes = new("field_notes");

    /// <summary>Two Glades that differ in everything but their Cover, their stones and their signs send a Guest at the edge the very same bytes.</summary>
    [Fact]
    public void AtTheEdgeOneNoticesThatSomethingIsDifferentAndNotWhat()
    {
        byte[] Bytes(GladeParts parts, out GladeView seen)
        {
            Match match = Staged("warm_stove", parts, fogOfWar: true, changes: "modes.long_combined.Glades.ListenSeconds=1");
            EntityId[] worker = TestGlades.Workers(match, Cyan, 1);
            TestMatches.Order(match, Cyan, MatchOrder.ListenAtGlade(Cyan, worker, match.Glades[0].Id));
            Assert.True(TestMatches.RunUntil(match, () => TestGlades.Seen(match, Cyan).Sign != null, 20f));
            seen = TestGlades.Seen(match, Cyan);
            using PacketWriter writer = new();
            MatchViewCodec.Write(writer, TestDeals.Seen(match, Cyan));
            return writer.ToArray();
        }

        byte[] watched = Bytes(new() { Twist = new("good_neighbours"), Prize = _notes, Hint = _tracks }, out GladeView one);
        byte[] begun = Bytes(new() { Twist = new("somebody_was_here"), Begun = new("strip"), Prize = new("lost_worker"), Ground = new("clay_only"), Hint = _tracks }, out _);
        Assert.Equal((_tracks, (GladeContentView?)null), (one.Hint, one.Content));
        Assert.Equal(watched, begun);
    }

    [Fact]
    public void WhatSomebodyBeganTakesHalf()
    {
        Match match = Staged("star_floor", new() { Twist = new("somebody_was_here"), Begun = new("mend"), Prize = _notes, Hint = _tracks });
        Match whole = TestPerils.Closed("star_floor");
        GladeChoiceView Of(Match at, string id) => TestPerils.Inside(at).Choices.Single(choice => choice.Id.Value == id);
        Assert.InRange(Of(match, "mend").Price[0].Amount * 2, Of(whole, "mend").Price[0].Amount, Of(whole, "mend").Price[0].Amount + 1);
        Assert.Equal(Of(whole, "mend").Seconds, Of(match, "mend").Seconds * 2);
        Assert.Equal((Of(whole, "read").Seconds, Of(whole, "read").Price), (Of(match, "read").Seconds, Of(match, "read").Price));
        TestGlades.Answer(match, new("mend"));
        ShippedGlades.Check(match, () => TestPerils.Closed("star_floor"), new("mend"));
    }

    /// <summary>What Cyan does in one is done in the other for whoever opened that. One that is opened later is found done.</summary>
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void WhatIsDoneInOneTwinIsDoneInTheOther(bool isOpen)
    {
        Match Create()
        {
            Match match = Staged("quiet_herd", new() { Twist = new("twins"), Prize = new("lost_worker"), Hint = new("sounds_twice") });
            EntityId other = match.AddGlade(new Vector3(6f, 0f, 22f), new("quiet_herd"), TestGlades.Rockfall);
            match.StageGlade(other, new("quiet_herd"), match.Glades[0].Parts);
            match.StageTwins(match.Glades[0].Id, other);
            return match;
        }

        Match match = Create();
        if (isOpen)
        {
            match.Glades[1].Open(match.Tick, Orange);
        }

        int people = TestPerils.PeopleOf(match, Orange);
        TestGlades.Answer(match, new("hunt"));
        TestMatches.RunTicks(match, 2);
        if (!isOpen)
        {
            Assert.Empty(match.Glades[1].Answers);
            match.Glades[1].Open(match.Tick, Orange);
            TestMatches.RunTicks(match, 2);
        }

        GladeAnswer answer = Assert.Single(match.Glades[1].Answers);
        Assert.Equal((new DefinitionId("hunt"), Orange, true), (answer.Choice, answer.Side, match.Glades[1].IsOver));
        Assert.Equal(people + 1, TestPerils.PeopleOf(match, Orange));
        ShippedGlades.Check(match, Create, answer.Choice);
    }

    /// <summary>The Cover waits until nobody is in the lane, and whoever is inside cuts their way out.</summary>
    [Fact]
    public void TheCoverClosesAndACrewInsideCutsItselfOut()
    {
        Match Create() => Staged("star_floor", new() { Twist = new("it_closes"), Prize = _notes, Hint = new("leaves_listen") }, changes: "modes.long_combined.Glades.Parts.Twists.it_closes.ClosesAfterSeconds=20");
        Match match = Create();
        EntityId[] workers = TestGlades.Workers(match, Cyan, 2);
        TestGlades.CutIn(match, Cyan, workers);
        TestMatches.RunTicks(match, 2);
        Assert.True(TestPerils.Inside(match).CloseSeconds > 0f);
        TestMatches.Order(match, Cyan, MatchOrder.GroupMove(MatchOrderKind.Move, Cyan, workers, TestGlades.Middle + new Vector3(0f, 0f, 3f), 1f, 0.2f));
        Assert.True(TestMatches.RunUntil(match, () => match.Glades[0].Cuts.Count == 0, 40f), "It never closed.");
        Assert.Empty(TestGlades.Seen(match, Cyan).Gone);
        Assert.NotEmpty(match.Piles);
        Assert.All(match.Piles, pile => Assert.True(match.Glades[0].Screen.IsInsideAt(pile.Position)));
        Assert.All(workers, worker => Assert.True(match.Glades[0].Screen.IsInsideAt(match.GetUnit(worker).Position)));
        ShippedGlades.Check(match, Create, new("closed"));

        Assert.Equal(OrderRejection.None, TestGlades.Open(match, Cyan, workers));
        Assert.True(TestMatches.RunUntil(match, () => TestGlades.Seen(match).Lanes.Count == 0, 160f), "Nobody cut a way out.");
        Assert.NotEmpty(match.Glades[0].Cuts);
        Assert.Null(TestPerils.Inside(match).CloseSeconds);
    }

    [Fact]
    public void ACrewWorksOnlyWhileAStormBlows()
    {
        Match match = Staged("star_floor", new() { Twist = new("storm_only"), Prize = _notes, Hint = new("hair_on_end") });
        TestGlades.CutIn(match, Cyan, TestGlades.Workers(match, Cyan, 3));
        match.StageWeather(WeatherPhase.Calm);
        TestPerils.Begin(match, "read", 2);
        TestMatches.RunTicks(match, 5 * TickRate.TicksPerSecond);
        Assert.Equal(0, TestGlades.CampOf(match, Cyan).FilledPerMille);
        match.StageWeather(WeatherPhase.Storm);
        TestMatches.RunTicks(match, 5 * TickRate.TicksPerSecond);
        Assert.True(TestGlades.CampOf(match, Cyan).FilledPerMille > 0);
    }

    /// <summary>One stone fewer stands, for whoever comes near enough to count. The view says so, and how dangerous it is.</summary>
    [Fact]
    public void AStoneThatFellOverIsSeenAtTheEdge()
    {
        Match match = Staged("old_foundry", new() { Twist = new("wrong_stone"), Prize = _notes }, fogOfWar: true);
        Assert.Equal(((GladeDanger?)null, false), (TestGlades.Seen(match, Cyan).Danger, TestGlades.Seen(match, Cyan).HasFallenStone));
        TestGlades.Workers(match, Cyan, 1);
        TestMatches.RunTicks(match, 30);
        Assert.Equal((GladeDanger.Perilous, true), (TestGlades.Seen(match, Cyan).Danger!.Value, TestGlades.Seen(match, Cyan).HasFallenStone));
    }

    /// <summary>Whoever moved in makes work slow until somebody deals with it, which leaves the rest as it was. Any other answer drives it off.</summary>
    [Theory]
    [InlineData("two_dead", "walk_them_home", "standing_dead")]
    [InlineData("weaver_above", "smoke_her_out", "weaver")]
    [InlineData("hungry_robbers", "feed_them", "king_subject")]
    public void WhoeverMovedInIsInTheWay(string tenant, string choice, string unit)
    {
        Match Create() => Staged("star_floor", new() { Twist = new("moved_in"), Tenant = new(tenant), Prize = _notes, Hint = _tracks });
        Match match = Create();
        int slow = SecondsOf(match, "brass");
        TestGlades.Answer(match, new(choice));
        Assert.True(slow > SecondsOf(match, "brass"));
        Assert.False(match.Glades[0].IsOver);
        ShippedGlades.Check(match, Create, new(choice));

        match = Create();
        TestGlades.Answer(match, new("brass"));
        Assert.True(match.Glades[0].IsOver);
        Assert.True(TestMatches.RunUntil(match, () => match.Units.All(each => each.Definition.Value != unit), 60f), "It never left.");
        ShippedGlades.Check(match, Create, new("brass"));
    }

    [Theory]
    [InlineData("mend", 1)]
    [InlineData("read", 0)]
    [InlineData("brass", -1)]
    public void NeighboursLikeWhatIsGentle(string choice, int sign)
    {
        Match match = Staged("star_floor", new() { Twist = new("good_neighbours"), Prize = _notes, Hint = _tracks });
        TestGlades.Answer(match, new(choice));
        Assert.Equal(sign, System.Math.Sign(match.RenownOf(Cyan)));
    }

    /// <summary>A Choice that can be given often would give many.</summary>
    [Fact]
    public void ThePrizeComesOnce()
    {
        Match Create() => Staged("star_floor", new() { Ground = new("crystal_and_water"), Prize = new("lost_worker") });
        Match AnsweredTwice(Match match)
        {
            TestGlades.Answer(match, new("read"));
            Assert.True(TestMatches.RunUntil(match, () => match.Glades[0].Answers.Count == 2, 300f));
            return match;
        }

        Match match = AnsweredTwice(Create());
        Assert.Equal(TestPerils.PeopleOf(AnsweredTwice(TestPerils.Closed("star_floor")), Cyan) + 1, TestPerils.PeopleOf(match, Cyan));
        Assert.Equal(2, match.Deposits.Count(deposit => match.Glades[0].Screen.IsInsideAt(deposit.Position)));
        ShippedGlades.Check(match, Create, new("read"));
    }

    /// <summary>An extra Relic is none that another Glade is about, and when nothing is left there is something else.</summary>
    [Fact]
    public void AnExtraRelicIsNoneThatAnotherGladeHas()
    {
        Match match = Staged("star_floor", new() { Prize = new("old_relic") });
        match.AddGlade(new Vector3(6f, 0f, 22f), new("empty_court"), TestGlades.Rockfall);
        match.AddGlade(new Vector3(-10f, 0f, -22f), new("later_clock"), TestGlades.Rockfall);
        TestGlades.Answer(match, new("brass"));
        Assert.Empty(TestPerils.Burdens(match));
        Assert.Contains(match.ResearchOf(Cyan)!.Studies, study => study.Knowledge > 0f);
    }

    private static int SecondsOf(Match match, string choice) => TestPerils.Inside(match).Choices.Single(each => each.Id.Value == choice).Seconds;

    private static Match Staged(string content, GladeParts parts, bool fogOfWar = false, params string[] changes)
    {
        Match match = TestPerils.Closed(content, fogOfWar, changes);
        match.StageGlade(match.Glades[0].Id, new(content), parts);
        return match;
    }
}
