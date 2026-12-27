using System.Linq;
using System.Numerics;
using NexusClash.Simulation.Buildings;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Goods;
using NexusClash.Simulation.Matches;
using NexusClash.Simulation.Orders;
using NexusClash.Simulation.Tests.Combat;
using NexusClash.Simulation.Tests.Shared;
using NexusClash.Simulation.Tests.Shared.Scenarios;
using NexusClash.Simulation.Views;
using NexusClash.Simulation.Weather;
using Xunit;
using static NexusClash.Simulation.Tests.Shared.TestResearch;

namespace NexusClash.Simulation.Tests.Research;

/// <summary>What each building to learn in gives that the others don't, and what it costs or risks.</summary>
public sealed class StudyBuildingTests
{
    [Fact]
    public void AGreatHallStudiesTwoTechnologiesAtOnceWhileItsCrewHasComforts()
    {
        Match match = Begin([.. Three().Select(each => each with { Knowledge = 100 })]);
        EntityId hall = CrewedHall(match);
        TestPower.AddGenerator(match, -11f, 8f);
        TestPower.Add(match, TestPower.Pylon, -7f, 6f);
        match.GetBuilding(hall).Works.Begin(UpgradeKind.Bigger, 1);
        match.StageGoods(hall, StoreRole.InTray, [new(TestMoods.Clothes, 1)]);
        Run(match, 1);
        Queue(match, First);
        Queue(match, Second);

        Run(match, 4);
        (float first, float second) = (StudyOf(match, First)!.Knowledge, StudyOf(match, Second)!.Knowledge);
        Assert.Equal(first, second, 0.5f);
        Assert.True(first > 2f);
        Assert.Equal(0, TestColonies.In(match, hall, StoreRole.InTray)[TestMoods.Clothes]);

        // The comfort lasts for four seconds of study.
        Run(match, 6);
        Assert.InRange(StudyOf(match, Second)!.Knowledge, second, second + 1f);
        Assert.True(StudyOf(match, First)!.Knowledge > first + 2f);
        Assert.Null(match.FindGoodsError());
    }

    [Fact]
    public void ASampleIsUsedUpWhereSomebodyStudiesAndOnlyWhileItTeachesAnything()
    {
        Match match = Begin(Three());
        EntityId hall = CrewedHall(match);
        match.StageGoods(hall, StoreRole.InTray, [new(Sample, 3)]);
        Run(match, 3);
        Assert.Equal(3, TestColonies.In(match, hall, StoreRole.InTray)[Sample]);

        Study(match, hall, First);
        Run(match, 3);

        Assert.True(Knows(match, First));
        Assert.Equal(1, TestColonies.In(match, hall, StoreRole.InTray)[Sample]);
        Assert.Null(match.FindGoodsError());
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void NotesGoOnFromTheCopyInTheVaultWhenTheirHallIsLost(bool isCopyThere)
    {
        Match match = Begin([Technology(First, Granary) with { Knowledge = 100, Breakthrough = [new(DeedKind.LoseUnit)] }]);
        EntityId hall = CrewedHall(match);
        EntityId vault = match.AddBuilding(SideId.Cyan, Vault, new Vector3(-11f, 0f, 10f));
        Study(match, hall, First);
        Run(match, 10);
        Give(match, MatchOrder.CopyPaper(SideId.Cyan, hall, First));
        Run(match, 6);
        float copied = StudyOf(match, First)!.Knowledge - 1f;
        match.StageGoods(vault, StoreRole.InTray, [new(MatchDefinitions.PaperOn(First), 1)]);
        Run(match, 10);
        Assert.True(StudyOf(match, First)!.Knowledge > copied + 5f);
        if (!isCopyThere)
        {
            match.Stores!.TryUse(vault, MatchDefinitions.PaperOn(First), GoodsFlow.Used);
            Run(match, 1);
        }

        LoseWorker(match);
        Give(match, MatchOrder.DebugDestroy(SideId.Cyan, hall));
        Run(match, 1);

        // The Breakthrough halves all that the copy doesn't hold.
        float left = isCopyThere ? copied : 0f;
        Assert.Equal(left, StudyOf(match, First)?.Knowledge ?? 0f, 1.1f);
        Assert.Equal((100f + left) / 2f, NoteOf(match, First).Price, 1.1f);
    }

    [Fact]
    public void AVaultKeepsWhatACrewLearnsWithNothingChosenUntilSomethingIs()
    {
        Match match = Begin([Technology(First, Granary) with { Knowledge = 100 }]);
        EntityId hall = CrewedHall(match);
        match.AddBuilding(SideId.Cyan, Vault, new Vector3(-11f, 0f, 10f));
        Run(match, 20);

        Study(match, hall, First);
        Run(match, 2);

        Assert.InRange(StudyOf(match, First)!.Knowledge, 9f, 10.1f);
    }

    [Fact]
    public void AnObservatoryLearnsFromAnOmenOnlyWithItsDomeOpenAndAllAtOnce()
    {
        Match match = Begin([Technology(First, Granary) with { Knowledge = 100 }]);
        EntityId observatory = match.AddBuilding(SideId.Cyan, Observatory, new Vector3(-11f, 0f, 10f));
        TestColonies.Crew(match, observatory);
        // Nobody works in the hall.
        Study(match, match.AddBuilding(SideId.Cyan, Hall, new Vector3(-4f, 0f, 0f)), First);
        float before = StudyOf(match, First)!.Knowledge;

        WatchOmen(match, observatory, isOpen: false);
        Assert.Equal(before, StudyOf(match, First)!.Knowledge, 0.01f);
        WatchOmen(match, observatory, isOpen: true);

        Assert.InRange(StudyOf(match, First)!.Knowledge, before + 5f, before + 6.01f);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void AStormHitsADomeThatIsStillOpenHalfwayThrough(bool isOpen)
    {
        Match match = Begin(Three());
        EntityId observatory = match.AddBuilding(SideId.Cyan, Observatory, new Vector3(-11f, 0f, 10f));
        EntityId[] crew = TestColonies.Crew(match, observatory);
        Give(match, MatchOrder.SetDome(SideId.Cyan, observatory, true));
        match.StageWeather(WeatherPhase.Storm);
        Run(match, 2);
        Give(match, MatchOrder.SetDome(SideId.Cyan, observatory, isOpen));
        match.StageWeather(WeatherPhase.Storm, 10f);
        int hp = match.GetBuilding(observatory).Hp;

        Run(match, 2);

        Assert.Equal(isOpen, match.GetBuilding(observatory).Hp < hp);
        Assert.Equal(isOpen, match.UnitsInsideOf(observatory).Any(unit => crew.Contains(unit.Id) && unit.Hp < unit.MaxHp));
    }

    [Fact]
    public void ATestUsesGoodsUpAndIsHeardByEverybodyThoughNotWhatItIs()
    {
        Match match = Begin([Technology(First, Granary) with { Knowledge = 100 }], fogOfWar: true);
        EntityId range = match.AddBuilding(SideId.Cyan, Range, new Vector3(-4f, 0f, 0f));
        TestColonies.Crew(match, range);
        Study(match, range, First);
        Run(match, 3);
        Assert.Equal(0f, StudyOf(match, First)!.Knowledge);
        Assert.Equal(OrderRejection.NotTestedThere, Give(match, MatchOrder.SetTest(SideId.Cyan, range, ShippedGoods.Wood)));
        Assert.Equal(OrderRejection.None, Give(match, MatchOrder.SetTest(SideId.Cyan, range, ShippedGoods.Metal)));
        match.StageGoods(range, StoreRole.InTray, [new(ShippedGoods.Metal, 1)]);

        TestHeard heard = Observer.FilterEvents(CombatTestMatches.RunTicksCollecting(match, 8 * TickRate.TicksPerSecond), null, match, Viewer.Of(SideId.Orange)).OfType<TestHeard>().Single();

        Assert.Equal((null, match.GetBuilding(range).Position), (heard.Good, heard.Position));
        Assert.InRange(StudyOf(match, First)!.Knowledge, 19f, 21f);
        Assert.Equal(0, TestColonies.In(match, range, StoreRole.InTray)[ShippedGoods.Metal]);
        Assert.Null(match.FindGoodsError());
    }

    private static void WatchOmen(Match match, EntityId observatory, bool isOpen)
    {
        Give(match, MatchOrder.SetDome(SideId.Cyan, observatory, isOpen));
        match.StageWeather(WeatherPhase.Omen);
        Run(match, match.Mode.Weather!.OmenSeconds + 1);
        match.StageWeather(WeatherPhase.Calm);
    }
}
