using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Goods;
using NexusClash.Simulation.Matches;
using NexusClash.Simulation.Orders;
using NexusClash.Simulation.People;
using NexusClash.Simulation.Tests.Shared;
using NexusClash.Simulation.Tests.Shared.Scenarios;
using NexusClash.Simulation.Units;
using NexusClash.Simulation.Views;
using Xunit;

namespace NexusClash.Simulation.Tests.People;

/// <summary>What happens when a colony misses too much for a whole cycle.</summary>
public sealed class WalkoutTests
{
    /// <summary>A Capital of 20 without any comfort at the end of a cycle, with 30 Bread in its HQ.</summary>
    private static Match BeginWalkout(int haulers = 0)
    {
        (Match match, _) = TestMoods.Begin(LongTiers.Capital, people: 20, haulers: haulers);
        TestMatches.SetGoods(match, SideId.Cyan, [new GoodAmount(TestMoods.Rations, 300), new GoodAmount(TestMoods.Bread, 30)]);
        EntityId sawmill = match.AddBuilding(SideId.Cyan, TestColonies.Sawmill, new Vector3(-4f, 0f, 14f));
        TestColonies.Crew(match, sawmill);
        Assert.Equal(MoodStep.Low, TestMoods.StepOf(match));
        TestMoods.RunCycle(match);
        Assert.Equal(MoodStep.Worst, match.MoodStepIs());
        return match;
    }

    [Fact]
    public void TheirShareStandsAtTheHqAndGoesBackToWorkOnceTheirWishIsBroughtThere()
    {
        Match match = BeginWalkout(haulers: 2);
        UnitState[] people = TestMoods.WhoWalkedOut(match);
        Assert.Equal(match.UnitCountOf(SideId.Cyan) * match.FactionOf(SideId.Cyan).Mood![MoodStep.Worst].WalkoutPercent / 100, people.Length);
        Assert.Equal(TestMoods.Bread, match.WishOf(SideId.Cyan)!.Value.Good);
        Assert.Equal(OrderRejection.WalkedOut, TestOrders.Move(match, [people[0].Id], Vector3.Zero).Rejection);
        Assert.True(TestMatches.RunUntil(match, () => people.All(unit => unit.Protest!.TicksThere > 0), 30f));

        Assert.Equal(OrderRejection.None, TestTiers.Give(match, MatchOrder.AnswerWish(SideId.Cyan, isGranted: true)));
        Assert.True(TestMatches.RunUntil(match, () => TestMoods.WhoWalkedOut(match).Length == 0, 90f), $"Only {TestTiers.Paid(match)} was brought.");

        Assert.Equal(MoodStep.Low, match.MoodStepIs());
        Assert.Null(match.WishOf(SideId.Cyan));
        Assert.Empty(TestTiers.Paid(match));
        Assert.All(people, unit => Assert.Contains(unit, match.Units.Concat(match.UnitsInside)));
        Assert.Null(match.FindGoodsError());
        Assert.Equal(OrderRejection.NobodyWishes, TestTiers.Give(match, MatchOrder.AnswerWish(SideId.Cyan, isGranted: true)));
    }

    /// <summary>What a step of the mood does is up to its numbers: with a share there, people walk out of one that comes at once, too, after a whole cycle at it.</summary>
    [Fact]
    public void PeopleWalkOutAtWhicheverStepSaysSo()
    {
        (Match match, _) = TestMoods.Begin(LongTiers.Town, people: 20, changes: "factions.elarans.Mood.Steps.1.WalkoutPercent=50");
        Assert.Equal(MoodStep.Low, TestMoods.StepOf(match));

        TestMoods.RunCycle(match);

        Assert.Equal((10, MoodStep.Low), (TestMoods.WhoWalkedOut(match).Length, TestMoods.StepOf(match)));
        match.MoodOf(SideId.Cyan)!.WishTicks = 1;
        TestMatches.RunTicks(match, 1);
        Assert.Equal((10, MoodStep.Low), (match.UnitCountOf(SideId.Cyan), TestMoods.StepOf(match)));
    }

    /// <summary>The nurse lies in the bed of her own Infirmary when all walk out, and is still hurt when they go back: she keeps her work, but goes to bed first.</summary>
    [Fact]
    public void TheHurtWhoWalkOutKeepTheirWorkAndRestBeforeTheyGoBackToIt()
    {
        (Match match, _) = TestMoods.Begin(LongTiers.Capital, people: 20, haulers: 2, changes: ["modes.long_combined.Hurt.RestSeconds=600", "factions.elarans.Mood.Steps.0.WalkoutPercent=100"]);
        TestMatches.SetGoods(match, SideId.Cyan, [new GoodAmount(TestMoods.Rations, 300), new GoodAmount(TestMoods.Bread, 200)]);
        EntityId sawmill = match.AddBuilding(SideId.Cyan, TestColonies.Sawmill, new Vector3(-4f, 0f, 14f));
        EntityId hurt = TestColonies.WorkerBeside(match, sawmill, new Vector3(4f, 0f, 0f));
        Assert.True(TestOrders.For(match, MatchOrderKind.Crew, [hurt], sawmill).Succeeded);
        TestInfirmaries.Wound(match, hurt);
        EntityId hq = TestColonies.HqOf(match);
        Assert.True(TestMatches.RunUntil(match, () => TestInfirmaries.LiesIn(match, hq, hurt), 30f));
        TestMoods.RunCycle(match);

        UnitState unit = TestInfirmaries.Anywhere(match, hurt);
        Assert.Equal((true, EntityId.None), (unit.Hurt != null, unit.Inside));
        Assert.Equal(sawmill, Assert.Single(unit.Protest!.Work.Orders).Target);

        for (int i = 0; i < 3; i++)
        {
            TestColonies.WorkerBeside(match, hq, new Vector3(7f, 0f, i)); // They bring the wish.
        }

        Assert.Equal(OrderRejection.None, TestTiers.Give(match, MatchOrder.AnswerWish(SideId.Cyan, isGranted: true)));
        Assert.True(TestMatches.RunUntil(match, () => unit.Protest == null, 90f), $"Only {TestTiers.Paid(match)} was brought.");
        Assert.True(TestMatches.RunUntil(match, () => TestInfirmaries.LiesIn(match, hq, hurt), 60f), "It went to work.");
        Assert.Equal(sawmill, Assert.Single(unit.Hurt!.Work!.Orders).Target);
    }

    [Theory]
    [InlineData(MoodStep.Best)]
    [InlineData(MoodStep.Normal)]
    public void WhoWaitsInVainLeavesForAProudRivalWithABedOrForGood(MoodStep rivalsStep)
    {
        Match match = BeginWalkout();
        match.AddBuilding(SideId.Orange, match.FactionOf(SideId.Orange).Hq, new Vector3(20f, 0f, 0f));
        match.AddBuilding(SideId.Orange, new DefinitionId("house"), new Vector3(20f, 0f, 14f));
        int leavers = TestMoods.WhoWalkedOut(match).Length;
        int before = match.UnitCountOf(SideId.Cyan);
        match.MoodOf(SideId.Cyan)!.WishTicks = 1;
        match.StageMood(SideId.Orange, rivalsStep);

        TickResult result = match.Step();

        int joined = rivalsStep == MoodStep.Best ? leavers : 0;
        Assert.Equal(before - leavers, match.UnitCountOf(SideId.Cyan));
        Assert.Equal(joined, match.UnitCountOf(SideId.Orange));
        Assert.Equal(joined, result.Events.OfType<PeopleLeft>().Single().Joined);
        Assert.Equal(joined > 0 ? 1 : 0, result.Events.OfType<PeopleJoined>().Count());
        Assert.Equal(0, match.MoodOf(SideId.Cyan)!.Lost);
        Assert.Equal(MoodStep.Low, match.MoodStepIs());
        Assert.Null(match.FindGoodsError());
    }

    /// <summary>All would go, but somebody has to bring what they ask for, and one who is hurt can't.</summary>
    [Fact]
    public void TheLastWorkerWhoCanWorkNeverWalksOut()
    {
        (Match match, _) = TestMoods.Begin(LongTiers.Capital, people: 0, changes: "factions.elarans.Mood.Steps.0.WalkoutPercent=100");
        foreach (EntityId hurt in TestColonies.WorkersOf(match).Take(3))
        {
            TestInfirmaries.Wound(match, hurt);
        }

        TestMoods.RunCycle(match);

        UnitState atWork = Assert.Single(match.Units.Concat(match.UnitsInside), unit => unit is { Side: SideId.Cyan, Gathering: not null, Protest: null });
        Assert.Null(atWork.Hurt);
        Assert.Equal(MoodStep.Worst, match.MoodStepIs());
        Assert.True(TestOrders.Move(match, [atWork.Id], Vector3.Zero).Succeeded);
    }

    /// <summary>Otherwise two missing habits, which cost two steps for the rest of the match, would drive people out in every cycle of it.</summary>
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void WhoLeavesForWantOfAHabitTakesItAlong(bool canBeHad)
    {
        (Match match, EntityId commons) = TestMoods.Begin(people: 20);
        if (canBeHad)
        {
            TestMoods.Stock(match, commons, TestMoods.Bread, TestMoods.Brandy);
            TestMoods.RunCycle(match);
            TestMoods.RunCycle(match);
            TestMoods.SetRow(match, commons, TestMoods.Bread, isOn: false);
            TestMoods.SetRow(match, commons, TestMoods.Brandy, isOn: false);
        }
        else
        {
            // Nothing here to make them from, and none left: they ask for something else.
            MoodRecord rules = match.FactionOf(SideId.Cyan).Mood!;
            match.MoodOf(SideId.Cyan)!.Comforts[rules.ComfortOf(TestMoods.Bread)].IsHabit = true;
            match.MoodOf(SideId.Cyan)!.Comforts[rules.ComfortOf(TestMoods.Brandy)].IsHabit = true;
        }

        TestMoods.RunCycle(match);
        Assert.NotEmpty(TestMoods.WhoWalkedOut(match));
        Assert.Equal(canBeHad, match.WishOf(SideId.Cyan)!.Value.Good is var wish && (wish == TestMoods.Bread || wish == TestMoods.Brandy));

        match.MoodOf(SideId.Cyan)!.WishTicks = 1;
        match.Step();
        TestMoods.RunCycle(match);

        Assert.Empty(TestMoods.WhoWalkedOut(match));
        Assert.Equal(MoodStep.Low, match.MoodStepIs());
        Assert.Single(match.MoodCausesOf(SideId.Cyan), cause => cause.Kind == MoodCauseKind.HabitMissing);
    }

    [Fact]
    public void PeopleOnlyAskForWhatTheirSideCanGetAtItsTierInThisWorld()
    {
        Match match = TestColonies.BeginOnMap(TestColonies.ForestWorld, ShippedElarans.Id, LongTiers.Settlement);
        Assert.Superset(new HashSet<DefinitionId> { TestMoods.Bread, TestMoods.Brandy }, match.GoodsInReachOf(SideId.Cyan));
        Assert.DoesNotContain(TestMoods.Clothes, match.GoodsInReachOf(SideId.Cyan));
        Assert.DoesNotContain(new DefinitionId("fizz"), match.GoodsInReachOf(SideId.Cyan));
        match.StageTier(SideId.Cyan, LongTiers.Town);
        Assert.Superset(new HashSet<DefinitionId> { TestMoods.Clothes, TestMoods.Jewels }, match.GoodsInReachOf(SideId.Cyan));

        // On bare ground there is nothing to make anything from: they ask for what lies in the HQ.
        match = BeginWalkout();
        Assert.Empty(match.GoodsInReachOf(SideId.Cyan));
        GoodAmount wish = match.WishOf(SideId.Cyan)!.Value;
        Assert.True(match.Goods.Available(SideId.Cyan, GoodsContext.SideWide, wish.Good) >= wish.Amount);
    }

    [Fact]
    public void ABotGrantsAWishItCanPayBeforeItsPeopleLeave()
    {
        StagedMatch stage = ScenarioBuilder.OnGeneratedMap(StageScenarios.DefaultSeed).InMode(TestColonies.Mode).InWorld(TestColonies.ForestWorld)
            .WithFactions(ShippedElarans.Id, TestFactions.Clankers).AtTier(SideId.Cyan, LongTiers.Capital)
            .WithGoods(SideId.Cyan, [new(TestMoods.Rations, 200), new(TestColonies.Planks, 60), new(TestColonies.Stone, 40), new(TestMoods.Bread, 40)]).WithBot(SideId.Cyan).Build();
        TestMoods.StepOf(stage.Match);
        TestMoods.RunCycle(stage.Match);
        Assert.NotEmpty(TestMoods.WhoWalkedOut(stage.Match));

        Assert.True(stage.RunUntil(() => TestMoods.WhoWalkedOut(stage.Match).Length == 0, stage.Match.FactionOf(SideId.Cyan).Mood!.WishSeconds - 30f));
        Assert.Null(stage.Match.FindGoodsError());
    }
}
