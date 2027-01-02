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
using NexusClash.Simulation.Weather;
using Xunit;

namespace NexusClash.Simulation.Tests.People;

/// <summary>What moves the mood of a colony, and what each of its steps does.</summary>
public sealed class MoodTests
{
    [Fact]
    public void ComfortsAboveWhatTheTierExpectsLiftTheMoodAndOneTooFewLowersIt()
    {
        (Match match, EntityId commons) = TestMoods.Begin();
        Assert.Equal(MoodStep.Normal, TestMoods.StepOf(match));
        TestMoods.Stock(match, commons, TestMoods.Bread);
        Assert.Equal(MoodStep.Best, TestMoods.StepOf(match));

        (match, commons) = TestMoods.Begin(LongTiers.Capital);
        TestMoods.Stock(match, commons, TestMoods.Bread);
        Assert.Equal(MoodStep.Low, TestMoods.StepOf(match));
        TestMoods.Stock(match, commons, TestMoods.Clothes);
        Assert.Equal(MoodStep.Normal, TestMoods.StepOf(match));
        TestMoods.Stock(match, commons, TestMoods.Brandy);
        Assert.Equal(MoodStep.Best, TestMoods.StepOf(match));
        Assert.Null(match.FindGoodsError());
    }

    [Fact]
    public void ProudPeopleArriveFasterAndWorkOnAfterTheBellUntilTheLastMoment()
    {
        int Arrived(bool isProud)
        {
            (Match match, EntityId commons) = TestMoods.Begin();
            TestMoods.Stock(match, commons, isProud ? [TestMoods.Bread] : []);
            match.StageWeather(WeatherPhase.Calm);
            int people = match.UnitCountOf(SideId.Cyan);
            TestMatches.RunTicks(match, TickRate.TicksPerSecond * 150);
            return match.UnitCountOf(SideId.Cyan) - people;
        }

        int steady = Arrived(isProud: false);
        (Match match, EntityId commons) = TestMoods.Begin();
        int faster = (int)(steady * match.FactionOf(SideId.Cyan).Mood![MoodStep.Best].ArrivalSpeed);
        Assert.InRange(Arrived(isProud: true), faster - 1, faster + 1);
        Assert.True(faster > steady + 1 && steady > 0);

        TestMoods.Stock(match, commons, TestMoods.Bread);
        TestMoods.StepOf(match);
        match.StageWeather(WeatherPhase.Omen);
        TestWeather.AddShelter(match, new Vector3(-20f, 0f, -12f));
        UnitState worker = match.GetUnit(TestColonies.WorkersOf(match)[0]);
        EntityId site = TestMatches.Place(match, SideId.Cyan, TestColonies.Depot, new Vector3(-6f, 0f, -12f)).Created;
        TestOrders.For(match, MatchOrderKind.Build, [worker.Id], site);
        TestWeather.Ring(match);
        TestMatches.RunTicks(match, TickRate.TicksPerSecond * 30);
        Assert.Null(worker.Refuge);
        Assert.True(match.CountSheltered(SideId.Cyan) > 0);

        match.StageWeather(WeatherPhase.Omen, 20f);
        TestMatches.RunTicks(match, TickRate.TicksPerSecond * 19);
        Assert.Contains(worker, match.UnitsInside);
        Assert.Null(match.FindGoodsError());
    }

    [Fact]
    public void WhileTheyGrumbleNobodyArrivesAndCrewsStartLateAfterAStorm()
    {
        (Match match, _) = TestMoods.Begin(LongTiers.Town);
        EntityId sawmill = match.AddBuilding(SideId.Cyan, TestColonies.Sawmill, new Vector3(-4f, 0f, 14f));
        TestColonies.Crew(match, sawmill);
        Assert.Equal(MoodStep.Low, TestMoods.StepOf(match));
        int people = match.UnitCountOf(SideId.Cyan);
        TestMatches.RunTicks(match, TickRate.TicksPerSecond * 60);
        Assert.Equal(people, match.UnitCountOf(SideId.Cyan));
        Assert.True(match.WorkSpeedOf(match.GetBuilding(sawmill)) > 0f);
        EntityId tower = match.AddBuilding(SideId.Cyan, TestWatches.Watchtower, new Vector3(4f, 0f, 14f));
        TestWatches.Man(match, tower);

        TestMoods.EndCycle(match);
        Assert.True(match.IsManned(match.GetBuilding(tower))); // Its keeper needs no hands to look out.
        Assert.Equal(0f, match.WorkSpeedOf(match.GetBuilding(sawmill)));
        TestMatches.RunTicks(match, TickRate.TicksPerSecond * match.MoodStepOf(SideId.Cyan)!.LateStartSeconds);
        Assert.True(match.WorkSpeedOf(match.GetBuilding(sawmill)) > 0f);
    }

    [Fact]
    public void AGrumblingColonyThatLostNearlyEverybodyGetsAsManyWorkersAsAMatchBeginsWith()
    {
        (Match match, _) = TestMoods.Begin(LongTiers.Town, people: 4);
        Assert.Equal(MoodStep.Low, TestMoods.StepOf(match));
        Assert.True(TestMatches.RunUntil(match, () => match.UnitCountOf(SideId.Cyan) == match.Mode.OpeningWorkers, 300f));
        TestMatches.RunTicks(match, TickRate.TicksPerSecond * 60);
        Assert.Equal(MoodStep.Low, TestMoods.StepOf(match));
        Assert.Equal(match.Mode.OpeningWorkers, match.UnitCountOf(SideId.Cyan));
    }

    [Fact]
    public void SoManyLostOrLeftOutsideInACycleCostAStepUntilTheNextOneIsOver()
    {
        (Match match, EntityId commons) = TestMoods.Begin(people: 24);
        TestMoods.Stock(match, commons, TestMoods.Bread);
        Assert.Equal(MoodStep.Best, TestMoods.StepOf(match));
        int perStep = match.FactionOf(SideId.Cyan).Mood!.LossesPerStep;
        void Lose(int count)
        {
            foreach (EntityId worker in TestColonies.WorkersOf(match).Take(count))
            {
                TestTiers.Destroy(match, worker);
            }
        }

        Lose(perStep - 1);
        Assert.Equal(MoodStep.Best, TestMoods.StepOf(match));
        Lose(1);
        Assert.Equal(MoodStep.Normal, TestMoods.StepOf(match));
        Lose(perStep);
        Assert.Equal(MoodStep.Low, TestMoods.StepOf(match));
        Assert.Contains(match.MoodCausesOf(SideId.Cyan), cause => cause is { Kind: MoodCauseKind.Losses, Steps: -2 } && cause.Amount == 2 * perStep);

        TestMoods.EndCycle(match);
        Assert.Equal(MoodStep.Low, TestMoods.StepOf(match));
        TestMoods.EndCycle(match);
        Assert.Equal(MoodStep.Best, TestMoods.StepOf(match));

        // Whoever a Storm finds outside counts like one who died, and nobody is proud after that.
        match.StageWeather(WeatherPhase.Storm, 10f);
        TestMatches.RunTicks(match, TickRate.TicksPerSecond * 11);
        Assert.True(match.MoodOf(SideId.Cyan)!.LeftOutside > perStep);
        Assert.True(TestMoods.StepOf(match) < MoodStep.Best);
    }

    [Fact]
    public void AComfortOfEnoughWholeCyclesBecomesAHabitAndCostsAStepWhenItIsGone()
    {
        MoodStep After(int cycles)
        {
            (Match match, EntityId commons) = TestMoods.Begin();
            TestMoods.Stock(match, commons, TestMoods.Bread);
            for (int i = 0; i < cycles; i++)
            {
                TestMoods.RunCycle(match);
            }

            Assert.Equal(OrderRejection.None, TestMoods.SetRow(match, commons, TestMoods.Bread, isOn: false));
            return TestMoods.StepOf(match);
        }

        int habit = TestMoods.Begin().Match.FactionOf(SideId.Cyan).Mood!.HabitCycles;
        Assert.Equal(MoodStep.Normal, After(habit - 1));
        Assert.Equal(MoodStep.Low, After(habit));
    }

    [Fact]
    public void ARowThatRanOutIsWorseThanNoRow()
    {
        (Match match, EntityId commons) = TestMoods.Begin();
        TestMoods.SetRow(match, commons, TestMoods.Bread);
        Assert.Equal(MoodStep.Normal, TestMoods.StepOf(match));
        match.StageGoods(commons, StoreRole.InTray, [new GoodAmount(TestMoods.Bread, 1)]);
        Assert.Equal(MoodStep.Best, TestMoods.StepOf(match));

        Assert.True(TestMatches.RunUntil(match, () => match.MoodOf(SideId.Cyan)!.Step == MoodStep.Low, 200f));

        Assert.Contains(match.MoodCausesOf(SideId.Cyan), cause => cause is { Kind: MoodCauseKind.EmptyRow, Steps: -1 });
        TestMoods.SetRow(match, commons, TestMoods.Bread, isOn: false);
        Assert.Equal(MoodStep.Normal, TestMoods.StepOf(match));
    }

    [Fact]
    public void TheSameLuxuryCountsHalfFromItsSecondCycleUntilThereWasAnother()
    {
        (Match match, EntityId commons) = TestMoods.Begin();
        TestMoods.Stock(match, commons, TestMoods.Brandy);
        Assert.Equal(MoodStep.Best, TestMoods.StepOf(match));
        TestMoods.RunCycle(match);
        Assert.Equal(MoodStep.Normal, TestMoods.StepOf(match));

        TestMoods.SetRow(match, commons, TestMoods.Brandy, isOn: false);
        TestMoods.Stock(match, commons, TestMoods.Jewels);
        TestMoods.RunCycle(match);
        TestMoods.SetRow(match, commons, TestMoods.Jewels, isOn: false);
        TestMoods.Stock(match, commons, TestMoods.Brandy);
        Assert.Equal(MoodStep.Best, TestMoods.StepOf(match));
    }

    [Fact]
    public void ACapitalNeedsTwoComfortsForAWholeCycleAndNobodyGrumblingAtItsEnd()
    {
        (Match match, EntityId commons) = TestMoods.Begin(LongTiers.Town);
        TierNeedRecord[] needs = [.. match.Mode.Tiers!.Steps[LongTiers.Capital].Needs];
        Assert.False(match.IsMet(SideId.Cyan, needs.Single(need => need.Kind == TierNeedKind.Comforts)));
        TestMoods.StepOf(match);
        TestMoods.EndCycle(match);
        Assert.False(match.IsMet(SideId.Cyan, needs.Single(need => need.Kind == TierNeedKind.NoGrumbling)));

        TestMoods.Stock(match, commons, TestMoods.Bread, TestMoods.Clothes);
        TestMoods.StepOf(match);
        Assert.False(match.IsMet(SideId.Cyan, needs.Single(need => need.Kind == TierNeedKind.Comforts)));
        TestMoods.RunCycle(match);

        Assert.All(needs, need => Assert.True(match.IsMet(SideId.Cyan, need)));
    }

    [Fact]
    public void HungryPeopleGrumbleAndMoreAfterAWholeCycleOfHunger()
    {
        (Match match, _) = TestMoods.Begin();
        TestMatches.SetGoods(match, SideId.Cyan, []);
        Assert.True(TestMatches.RunUntil(match, () => match.MoodOf(SideId.Cyan)!.Step == MoodStep.Low, 420f));
        Assert.Contains(match.MoodCausesOf(SideId.Cyan), cause => cause is { Kind: MoodCauseKind.Hungry, Steps: -1 });

        TestMoods.EndCycle(match); // They still had something to eat when this one began.
        TestMoods.RunCycle(match);
        TestMoods.StepOf(match);
        Assert.Contains(match.MoodCausesOf(SideId.Cyan), cause => cause is { Kind: MoodCauseKind.Hungry, Steps: -2 });
    }
}
