using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using NexusClash.Simulation.Buildings;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Glades;
using NexusClash.Simulation.Goods;
using NexusClash.Simulation.Matches;
using NexusClash.Simulation.Orders;
using NexusClash.Simulation.Tests.Glades.Perils;
using NexusClash.Simulation.Tests.Shared;
using NexusClash.Simulation.Units;
using NexusClash.Simulation.Views;
using Xunit;

namespace NexusClash.Simulation.Tests.Glades;

/// <summary>What technologies teach about Glades: to read them from outside, to go about them quietly, and to break in.</summary>
public sealed class GladeWayTests
{
    private const SideId Cyan = SideId.Cyan;
    private const SideId Orange = SideId.Orange;
    private static readonly DefinitionId _readTheEdge = new("read_the_edge");
    private static readonly DefinitionId _carefulHands = new("careful_hands");
    private static readonly DefinitionId _crowbars = new("crowbars");

    [Fact]
    public void OnlyAMatchWithGladesHasTechnologiesAboutThem()
    {
        Match without = TestColonies.Begin();
        Match with = TestGlades.Begin();

        Assert.False(without.ShownTo(Cyan).Contains(NumberOf(without, _readTheEdge)));
        Assert.All([_readTheEdge, _carefulHands, _crowbars, new DefinitionId("tame_guardians"), new DefinitionId("waking_the_ruins")], each => Assert.True(with.ShownTo(Cyan).Contains(NumberOf(with, each)), each.Value));
    }

    /// <summary>The reader hears all of it, also where somebody has listened before; the other Side hears nothing.</summary>
    [Fact]
    public void WhoReadsTheEdgeLearnsAllThatIsInside()
    {
        Match match = TestGlades.Begin(fogOfWar: true, changes: "modes.long_combined.Glades.ListenSeconds=5");
        EntityId[] workers = TestGlades.Workers(match, Cyan, 1);
        EntityId glade = TestGlades.Seen(match).Id;
        Assert.True(TestMatches.Order(match, Cyan, MatchOrder.ListenAtGlade(Cyan, workers, glade)).Succeeded);
        Assert.True(TestMatches.RunUntil(match, () => TestGlades.Seen(match, Cyan).Sign != null, 20f));
        Assert.Equal(OrderRejection.KnownAlready, TestMatches.Order(match, Cyan, MatchOrder.ListenAtGlade(Cyan, workers, glade)).Rejection);

        match.StageTechnologies(Cyan, _readTheEdge);
        Assert.True(TestMatches.Order(match, Cyan, MatchOrder.ListenAtGlade(Cyan, workers, glade)).Succeeded);
        Assert.True(TestMatches.RunUntil(match, () => TestGlades.Seen(match, Cyan).Content != null, 20f));
        Assert.Null(TestGlades.Seen(match, Orange).Content);
    }

    /// <summary>The clock stands, two Choices of three can be had, each in twice the time, and it all goes on after a Keyframe.</summary>
    [Fact]
    public void CarefulCrewsLetAGladeSleepAndTakeTwoChoices()
    {
        Match match = Quietly("courier_ship");
        Assert.Equal((true, null), (TestPerils.Inside(match).IsAsleep, TestPerils.Inside(match).SecondsLeft));
        (EntityId camp, _) = ByWay(match, "people", 3);
        TestMatches.RunTicks(match, 120 * TickRate.TicksPerSecond);
        Assert.Empty(TestPerils.Inside(match).Answers);

        Match restored = TestKeyframes.AssertPlaysOn(match, () => TestPerils.Closed("courier_ship"), each => TestPerils.WaitForAnswer(each, "people", 80f));
        Assert.False(TestPerils.Inside(restored).IsOver);
        Assert.Equal(OrderRejection.None, Choose(restored, Cyan, camp, "push"));
        TestGlades.Crew(restored, Cyan, camp, TestGlades.Workers(restored, Cyan, 3));
        Assert.True(TestMatches.RunUntil(restored, () => TestPerils.Inside(restored).IsOver, 200f));
        Assert.Equal(["people", "push"], TestPerils.Inside(restored).Answers.Select(answer => answer.Choice.Value));
        Assert.False(TestPerils.Inside(restored).HasClockRun);
        Assert.Null(restored.FindGoodsError());
    }

    /// <summary>It may do without its second Choice: it wakes a Ruin there, or is out of the match. Until then nobody else has anything to do there.</summary>
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void ACarefulSideThatWantsNoMoreLeavesTheGladeOver(bool builds)
    {
        Match match = Quietly("courier_ship");
        (EntityId camp, _) = ByWay(match, "people", 3);
        TestPerils.WaitForAnswer(match, "people", 200f);
        Assert.False(TestPerils.Inside(match).IsOver);
        if (builds)
        {
            DefinitionId fort = new("ruin_fort");
            match.StageTechnologies(Cyan, _readTheEdge, _carefulHands, new DefinitionId("waking_the_ruins"));
            match.StageTechnologies(Orange, new DefinitionId("waking_the_ruins"));
            TestMatches.Order(match, Cyan, MatchOrder.ForBuilding(MatchOrderKind.Deconstruct, Cyan, camp));
            Assert.True(TestMatches.RunUntil(match, () => !match.TryGetBuilding(camp, out _), 60f));
            foreach (SideId side in new[] { Orange, Cyan })
            {
                TestMatches.SetGoods(match, side, [new GoodAmount(TestColonies.Planks, 200), new GoodAmount(TestColonies.Stone, 200)]);
                OrderRejection shown = OrderRejections.From(PlacementPreview.Check(TestDeals.Seen(match, side), match.Definitions, match.Settings, side, fort, TestGlades.Middle).Rejection);
                OrderRejection told = TestMatches.Place(match, side, fort, TestGlades.Middle).Rejection;
                Assert.Equal(side == Cyan ? OrderRejection.None : OrderRejection.NeedsEmptiedGlade, told);
                Assert.Equal(told, shown);
            }
        }
        else
        {
            TestMatches.Order(match, Cyan, MatchOrder.Surrender(Cyan));
        }

        TestMatches.RunTicks(match, 2);
        Assert.True(match.Glades[0].IsOver);
    }

    [Fact]
    public void ACarefulCrewThatLeavesLosesItsWork()
    {
        Match match = Quietly("courier_ship");
        (EntityId camp, _) = ByWay(match, "people", 3);
        TestMatches.RunTicks(match, 30 * TickRate.TicksPerSecond);
        Assert.True(TestGlades.CampOf(match, Cyan).FilledPerMille > 0);

        TestMatches.Order(match, Cyan, MatchOrder.ReleaseCrew(Cyan, camp, []));
        TestMatches.RunTicks(match, 2);
        Assert.Equal(0, TestGlades.CampOf(match, Cyan).FilledPerMille);
    }

    /// <summary>A rival at work there in the plain way starts the clock, and so does the first shot at what sleeps.</summary>
    [Fact]
    public void ASleepingGladeWakesForWhoeverIsLoud()
    {
        Match worked = Quietly("courier_ship");
        EntityId camp = TestGlades.AddCamp(worked, Orange);
        Assert.Equal(OrderRejection.None, TestGlades.Choose(worked, Orange, camp, new DefinitionId("people")));
        EntityId[] crew = [.. Enumerable.Range(0, 3).Select(i => worked.SpawnUnit(Orange, TestColonies.WorkerOf(worked), TestGlades.Middle + new Vector3(-3f, 0f, i - 2f)))];
        TestGlades.Crew(worked, Orange, camp, crew);
        Assert.True(TestMatches.RunUntil(worked, () => TestPerils.Inside(worked) is { IsAsleep: false, SecondsLeft: not null }, 5f));

        Match hit = Quietly("weaver", fogOfWar: true);
        UnitState weaver = TestPerils.TheOnly(hit, "weaver");
        EntityId fighter = hit.SpawnUnit(Cyan, TestPerils.Guard, weaver.Position + new Vector3(-2f, 0f, 0f));
        TestMatches.Order(hit, Cyan, MatchOrder.ForUnits(MatchOrderKind.Attack, Cyan, [fighter], weaver.Id));
        List<TickEvent> events = [];
        Assert.True(TestMatches.RunUntil(hit, () => TestPerils.Inside(hit) is { IsAsleep: false, SecondsLeft: not null }, 20f, events));

        // Whoever opened it is told that it woke, and no rival who is far away.
        ForbiddenNews woke = Assert.Single(events.OfType<ForbiddenNews>(), news => news.Kind == ForbiddenNewsKind.GladeWoke);
        Assert.Single(Observer.FilterEvents([woke], null, hit, Viewer.Of(Cyan)));
        Assert.Empty(Observer.FilterEvents([woke], null, hit, Viewer.Of(Orange)));
    }

    /// <summary>Within seconds, for nothing and for half; then she is after the nearest colony, her clock goes on, and nobody in a Glade talks to that Side any more.</summary>
    [Fact]
    public void WhoBreaksInGetsHalfAndWakesWhateverLivesThere()
    {
        Match match = TestPerils.Opened("weaver");
        match.StageTechnologies(Cyan, _readTheEdge, _crowbars);
        int before = TestPerils.PeopleOf(match, Cyan);
        Vector3 post = TestPerils.TheOnly(match, "weaver").Neutral!.Post;
        ByWay(match, "smoke", 2);
        TestPerils.WaitForAnswer(match, "smoke", 5f);
        Assert.Equal(before + 2 + 1, TestPerils.PeopleOf(match, Cyan));
        Assert.True(TestPerils.Inside(match) is { IsOver: true, SecondsLeft: > 0f });
        Assert.NotEqual(post, TestPerils.TheOnly(match, "weaver").Neutral!.Post);
        Assert.Contains(new DefinitionId("creatures"), TestDeals.Seen(match, Cyan).Glades!.Grudges);
        Assert.Null(match.FindGoodsError());
    }

    [Fact]
    public void NobodyBreaksHalfARelicOut()
    {
        Match match = TestPerils.Opened("later_clock");
        match.StageTechnologies(Cyan, _readTheEdge, _crowbars);
        EntityId camp = TestGlades.AddCamp(match, Cyan);
        Assert.Equal(OrderRejection.CannotBreakIn, Choose(match, Cyan, camp, "stop"));
        Assert.Equal(OrderRejection.InvalidOrder, Choose(match, Cyan, camp, "nothing"));
    }

    /// <summary>What Sides do in Glades counts for the Breakthroughs of the technologies about them.</summary>
    [Fact]
    public void AnsweringAPerilousGladeIsADeed()
    {
        Match match = TestPerils.Opened("weaver");
        SideResearchPrices before = new(match);
        TestPerils.Begin(match, "feed", 1, TestPerils.Meat, 40);
        TestPerils.WaitForAnswer(match, "feed", 30f);
        Assert.True(before.IsCheaperNow("careful_hands"));
        Assert.True(before.IsCheaperNow("tame_guardians"));
        Assert.False(before.IsCheaperNow("waking_the_ruins"));
    }

    private sealed class SideResearchPrices(Match match)
    {
        private readonly float[] _before = [.. Enumerable.Range(0, match.ResearchOf(Cyan)!.Tree.Technologies.Count).Select(number => match.KnowledgeFor(Cyan, number))];

        public bool IsCheaperNow(string technology) => match.KnowledgeFor(Cyan, NumberOf(match, new DefinitionId(technology))) < _before[NumberOf(match, new DefinitionId(technology))];
    }

    private static int NumberOf(Match match, DefinitionId technology) => match.ResearchOf(Cyan)!.Tree.NumberOf(technology)!.Value;

    /// <summary>A Glade that Cyan has cut open after it learned Careful Hands.</summary>
    private static Match Quietly(string content, bool fogOfWar = false)
    {
        Match match = TestPerils.Closed(content, fogOfWar);
        match.StageTechnologies(Cyan, _readTheEdge, _carefulHands);
        TestGlades.CutIn(match, Cyan, TestGlades.Workers(match, Cyan, 3));
        TestMatches.RunTicks(match, 2);
        return match;
    }

    private static OrderRejection Choose(Match match, SideId side, EntityId camp, string choice) =>
        TestMatches.Order(match, side, MatchOrder.ChooseInGlade(side, camp, new DefinitionId(choice), byWay: true)).Rejection;

    private static (EntityId Camp, EntityId[] Crew) ByWay(Match match, string choice, int workers)
    {
        EntityId camp = TestGlades.AddCamp(match, Cyan);
        Assert.Equal(OrderRejection.None, Choose(match, Cyan, camp, choice));
        foreach (GoodAmount need in TestGlades.CampOf(match, Cyan).Needs)
        {
            TestGlades.Bring(match, camp, need.Good, need.Amount);
        }

        EntityId[] crew = TestGlades.Workers(match, Cyan, workers);
        TestGlades.Crew(match, Cyan, camp, crew);
        return (camp, crew);
    }
}
