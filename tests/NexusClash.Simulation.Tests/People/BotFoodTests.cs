using System.Linq;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Goods;
using NexusClash.Simulation.Matches;
using NexusClash.Simulation.Tests.Shared;
using NexusClash.Simulation.Tests.Shared.Scenarios;
using Xunit;

namespace NexusClash.Simulation.Tests.People;

/// <summary>A Bot cooks nothing yet (#133), but gathers what grows wild before its people go hungry.</summary>
public sealed class BotFoodTests
{
    [Fact]
    public void ABotShortOfFoodSendsSomebodyToGatherWhatGrowsWild()
    {
        // A Map with Berries 31 m from the HQ: what is tested is that it goes for them, not how far they are.
        StagedMatch stage = WithoutFood(wood: 500, ore: 400, StageScenarios.DefaultSeed + 1);
        DefinitionId[] eats = [.. stage.Match.FactionOf(SideId.Cyan).NeedFor(NeedKind.Food)!.Choices.Select(choice => choice.Good)];

        Assert.True(stage.RunUntil(() => stage.Match.Units.Any(unit => unit.Side == SideId.Cyan && unit.Gathering is { Station.IsNone: false } job
            && stage.Match.Definitions.GetBuilding(stage.Match.GetBuilding(job.Station).Definition).StationGood is DefinitionId good && eats.Contains(good)), 360f), "Nobody gathers food.");
    }

    [Fact]
    [Trait("Category", "Soak")]
    public void ABotWithoutFoodLivesOnWhatGrowsWild()
    {
        StagedMatch stage = WithoutFood(wood: 80, ore: 60);
        int hungryTicks = 0;
        int ticks = 0;

        stage.RunFor(900f, _ =>
        {
            FoodState food = stage.Match.FoodOf(SideId.Cyan)!.Value;
            hungryTicks += food.Hungry * 2 > food.Eaters ? 1 : 0;
            ticks++;
        });

        Assert.True(hungryTicks * 10 < ticks, $"Most of them were hungry for {hungryTicks} of {ticks} ticks.");
        Assert.Null(stage.Match.FindGoodsError());
    }

    private static StagedMatch WithoutFood(int wood, int ore, int seed = StageScenarios.DefaultSeed) => ScenarioBuilder.OnGeneratedMap(seed).InMode(TestColonies.Mode).InWorld(TestColonies.ForestWorld)
        .WithFactions(ShippedElarans.Id, TestFactions.Clankers)
        .WithGoods(SideId.Cyan, [new(TestColonies.Planks, 60), new(TestColonies.Stone, 40), new(ShippedGoods.Wood, wood), new(ShippedGoods.Ore, ore)])
        .WithBot(SideId.Cyan).Build();
}
