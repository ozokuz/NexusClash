using System.Linq;
using System.Numerics;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Goods;
using NexusClash.Simulation.Matches;
using NexusClash.Simulation.Orders;
using NexusClash.Simulation.Tests.Shared;
using NexusClash.Simulation.Weather;
using Xunit;

namespace NexusClash.Simulation.Tests.Research;

/// <summary>Field Camps: a tent far from any Depot, for a Storm and for a meal, that packs up for all it cost.</summary>
public sealed class FieldCampTests
{
    private static readonly DefinitionId _camp = new("field_camp");
    private static readonly DefinitionId _planks = new("planks");

    [Theory]
    [InlineData("elarans")]
    [InlineData("clankers")]
    public void PeopleFarFromHomeSitOutAStormInACampAndPackItUpForAllItCost(string faction)
    {
        Match match = TestColonies.Begin(new DefinitionId(faction));
        EntityId camp = match.AddBuilding(SideId.Cyan, _camp, new Vector3(24f, 0f, 14f));
        EntityId[] crew = [.. Enumerable.Range(0, 2).Select(i => TestColonies.WorkerBeside(match, camp, new Vector3(3f, 0f, i)))];
        match.StageWeather(WeatherPhase.Omen);
        TestWeather.RingAndWait(match);
        Assert.True(TestColonies.AreInside(match, camp, crew));

        match.StageWeather(WeatherPhase.Calm);
        TestMatches.RunTicks(match, 2);
        Assert.True(TestOrders.OnBuilding(match, MatchOrderKind.Deconstruct, camp).Succeeded);
        Assert.True(TestMatches.RunUntil(match, () => !match.TryGetBuilding(camp, out _), 60f), "It never packed up.");
        TestMatches.RunTicks(match, 1);
        Assert.Equal(match.Definitions.GetBuilding(_camp).Cost[_planks], match.Piles.Where(pile => pile.Good == _planks).Sum(pile => pile.Amount));
        Assert.Null(match.FindGoodsError());
    }

    [Fact]
    public void WhoWorksOutThereEatsWhatIsInTheCamp()
    {
        Match match = TestColonies.Begin();
        EntityId camp = match.AddBuilding(SideId.Cyan, _camp, new Vector3(24f, 0f, 14f));
        DefinitionId food = match.FactionOf(SideId.Cyan).Food!.Good;
        match.StageGoods(camp, StoreRole.Larder, [new GoodAmount(food, 5)]);
        EntityId worker = TestColonies.WorkerBeside(match, camp, new Vector3(5f, 0f, 0f));
        match.GetUnit(worker).TicksToMeal = 1;

        Assert.True(TestMatches.RunUntil(match, () => TestColonies.In(match, camp, StoreRole.Larder).Total < 5, 20f), "Nobody ate.");
    }
}
