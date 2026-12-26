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
    [Trait("Category", "Soak")]
    public void ABotWithoutFoodLivesOnWhatGrowsWild()
    {
        StagedMatch stage = ScenarioBuilder.OnGeneratedMap(StageScenarios.DefaultSeed).InMode(TestColonies.Mode).InWorld(TestColonies.ForestWorld)
            .WithFactions(ShippedElarans.Id, TestFactions.Clankers)
            .WithGoods(SideId.Cyan, [new(TestColonies.Planks, 60), new(TestColonies.Stone, 40), new(ShippedGoods.Wood, 80), new(ShippedGoods.Ore, 60)])
            .WithBot(SideId.Cyan).Build();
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
}
