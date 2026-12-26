using System.Linq;
using System.Numerics;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Goods;
using NexusClash.Simulation.Heroes;
using NexusClash.Simulation.Matches;
using NexusClash.Simulation.Orders;
using NexusClash.Simulation.Tests.Shared;
using NexusClash.Simulation.Tests.Shared.Scenarios;
using NexusClash.Simulation.Units;
using NexusClash.Simulation.Weather;
using Xunit;

namespace NexusClash.Simulation.Tests.People;

/// <summary>Whatever takes somebody away from its work gives it back whole. What each interruption is about has its tests with that.</summary>
public sealed class InterruptedWorkTests
{
    public enum Interruption
    {
        Bell,
        Bed,
        Walkout,
    }

    /// <summary>A repair is no Order that a player gives: a Hero called for it, and with that goes how fast it is.</summary>
    [Theory]
    [InlineData(Interruption.Bell)]
    [InlineData(Interruption.Bed)]
    [InlineData(Interruption.Walkout)]
    public void WhoRepairedForAHeroRepairsOnAfterwardsAndThenDoesWhatWaited(Interruption interruption)
    {
        (Match match, _) = TestMoods.Begin(LongTiers.Capital, people: 7, haulers: 2, changes: ["factions.elarans.Mood.Steps.0.WalkoutPercent=100", "buildings.sawmill.MaxHp=3000"]);
        TestMatches.SetGoods(match, SideId.Cyan, [new GoodAmount(TestMoods.Rations, 300), new GoodAmount(TestMoods.Bread, 200)]);
        EntityId sawmill = match.AddBuilding(SideId.Cyan, TestColonies.Sawmill, new Vector3(-4f, 0f, 14f));
        match.GetBuilding(sawmill).TakeDamage(2000, 0f);
        EntityId worker = TestColonies.WorkerBeside(match, sawmill, new Vector3(4f, 0f, 0f));
        EntityId hero = match.SpawnUnit(SideId.Cyan, ShippedHeroes.Maren, new Vector3(4f, 0f, 14f));
        TestHeroes.MustCast(match, hero, AbilitySlot.Support, target: sawmill);
        UnitState unit = match.GetUnit(worker);
        Assert.True(TestOrders.Queue(match, MatchOrderKind.Crew, [worker], sawmill).Succeeded);
        float speed = ShippedDefinitions.Effect<CallBuilders>(ShippedHeroes.Maren).RepairHpPerSecond;
        Assert.Equal((sawmill, speed), (unit.Builder!.ConstructionSite, unit.Builder.RepairHpPerSecond));

        switch (interruption)
        {
            case Interruption.Bell:
                match.StageWeather(WeatherPhase.Omen);
                TestWeather.RingAndWait(match);
                TestWeather.AllClear(match);
                break;
            case Interruption.Bed:
                TestInfirmaries.Wound(match, worker);
                Assert.True(TestMatches.RunUntil(match, () => TestInfirmaries.LiesIn(match, TestColonies.HqOf(match), worker), 40f));
                TestInfirmaries.SecondsToGetWell(match, worker);
                break;
            case Interruption.Walkout:
                TestMoods.RunCycle(match);
                Assert.NotNull(unit.Protest);
                for (int i = 0; i < 3; i++)
                {
                    TestColonies.WorkerBeside(match, TestColonies.HqOf(match), new Vector3(7f, 0f, i)); // They bring the wish.
                }

                Assert.Equal(OrderRejection.None, TestTiers.Give(match, MatchOrder.AnswerWish(SideId.Cyan, isGranted: true)));
                Assert.True(TestMatches.RunUntil(match, () => unit.Protest == null, 90f), $"Only {TestTiers.Paid(match)} was brought.");
                break;
        }

        TestMatches.RunTicks(match, 2);
        Assert.Equal((sawmill, speed), (unit.Builder.ConstructionSite, unit.Builder.RepairHpPerSecond));
        Assert.Equal(UnitOrderKind.Crew, Assert.Single(unit.Queue.Entries).Kind);
    }
}
