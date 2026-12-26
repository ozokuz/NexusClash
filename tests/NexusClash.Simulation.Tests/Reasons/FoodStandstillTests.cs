using System.Linq;
using System.Numerics;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Goods;
using NexusClash.Simulation.Matches;
using NexusClash.Simulation.Net;
using NexusClash.Simulation.Reasons;
using NexusClash.Simulation.Tests.Shared;
using NexusClash.Simulation.Views;
using Xunit;

namespace NexusClash.Simulation.Tests.Reasons;

/// <summary>A Side short of food sees for how long it lasts, and is warned with the cause.</summary>
public sealed class FoodStandstillTests
{
    private static readonly DefinitionId _rations = new("rations");
    private static readonly DefinitionId _bread = new("bread");

    /// <summary>The Bakery has the bread in its tray, but nobody hauls it. The alarm is there before the last meal is eaten, and stays when there is none.</summary>
    [Fact]
    public void AnHqShortOfFoodRaisesAnAlarmWithWhatKeepsTheFoodAway()
    {
        Match match = TestColonies.Begin(haulers: 0);
        EntityId hq = TestColonies.HqOf(match);
        EntityId bakery = match.AddBuilding(SideId.Cyan, new DefinitionId("bakery"), match.GetBuilding(hq).Position + new Vector3(10f, 0f, 0f));
        TestMatches.SetGoods(match, SideId.Cyan, [new GoodAmount(_rations, 40)]);
        Assert.Null(match.WhyStopped(match.GetBuilding(hq)));
        match.StageGoods(bakery, StoreRole.OutTray, [new GoodAmount(_bread, 10)]);

        foreach (int left in new[] { 1, 0 })
        {
            TestMatches.SetGoods(match, SideId.Cyan, [new GoodAmount(_rations, left)]);
            match.StageGoods(bakery, StoreRole.OutTray, [new GoodAmount(_bread, 10)]);
            Standstill why = match.WhyStopped(match.GetBuilding(hq))!;
            Assert.Equal([(ReasonKind.NoFood, hq), (ReasonKind.LiesAt, bakery), (ReasonKind.NoHaulersWanted, hq)], why.Steps.Select(step => (step.Kind, step.At)));
            match.ForgetShownReasons();
            Assert.Contains(Alarm.Of(Observer.Observe(match, Viewer.Of(SideId.Cyan))), alarm => alarm.Stopped.Contains(hq));
        }
    }

    /// <summary>Nobody has a meal now, so that it is an alarm even while somebody sees to it.</summary>
    [Fact]
    public void WithoutAnyMealItIsAnAlarmEvenWhileFoodIsOnItsWay()
    {
        Match match = TestColonies.Begin(haulers: 4);
        EntityId hq = TestColonies.HqOf(match);
        EntityId bakery = match.AddBuilding(SideId.Cyan, new DefinitionId("bakery"), match.GetBuilding(hq).Position + new Vector3(10f, 0f, 0f));
        TestMatches.SetGoods(match, SideId.Cyan, []);
        match.StageGoods(bakery, StoreRole.OutTray, [new GoodAmount(_bread, 10)]);

        Assert.True(TestMatches.RunUntil(match, () => match.WhyStopped(match.GetBuilding(hq))?.Cause.Kind == ReasonKind.OnItsWay, 20f));
        Assert.Equal(StandstillWeight.Stuck, match.WhyStopped(match.GetBuilding(hq))!.Weight);
        Assert.True(TestMatches.RunUntil(match, () => match.WhyStopped(match.GetBuilding(hq)) == null, 60f));
    }

    [Fact]
    public void OnlyTheSideItselfSeesHowLongItsFoodLastsAndNobodySeesAnyOfAFactionThatDoesNotEat()
    {
        Match match = TestColonies.Begin();
        TestMatches.SetGoods(match, SideId.Cyan, [new GoodAmount(_rations, 12)]);
        MatchView own = Observer.Observe(match, Viewer.Of(SideId.Cyan)) with { Fog = null };

        FoodState food = own.SideOf(SideId.Cyan)!.Food!.Value;
        Assert.Equal((12, match.UnitCountOf(SideId.Cyan)), (food.Meals, food.Eaters));
        Assert.Equal(food, MatchSnapshot.Decode(MatchSnapshot.Encode(own, [])).View.SideOf(SideId.Cyan)!.Food);
        Assert.Null(Observer.Observe(match, Viewer.Of(SideId.Orange)).SideOf(SideId.Cyan)!.Food);

        Match clankers = TestColonies.Begin(new DefinitionId("clankers"));
        Assert.Null(Observer.Observe(clankers, Viewer.Of(SideId.Cyan)).SideOf(SideId.Cyan)!.Food);
        Assert.Null(clankers.WhyStopped(clankers.GetBuilding(TestColonies.HqOf(clankers))));
    }
}
