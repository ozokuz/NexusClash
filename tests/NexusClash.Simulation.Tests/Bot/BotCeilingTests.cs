using System.Linq;
using System.Numerics;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Goods;
using NexusClash.Simulation.Matches;
using NexusClash.Simulation.Tests.Shared;
using NexusClash.Simulation.Tests.Shared.Scenarios;
using Xunit;

namespace NexusClash.Simulation.Tests.Bot;

/// <summary>What a Bot does where the ceiling comes down.</summary>
public sealed class BotCeilingTests(ITestOutputHelper output)
{
    [Fact]
    public void ABotPropsUpWhatIsShownNearItsBuildings()
    {
        StagedMatch stage = ScenarioBuilder.OnGeneratedMap(StageScenarios.DefaultSeed).InMode(TestColonies.Mode).InWorld(new DefinitionId("hollow_below"))
            .WithFactions(ShippedElarans.Id, TestFactions.Clankers).WithGoods(SideId.Cyan, [new(new("planks"), 40), new(ShippedGoods.Wood, 100), new(ShippedGoods.Ore, 100)]).WithBot(SideId.Cyan).Build();
        Match match = stage.Match;
        stage.RunFor(0.1f);
        Vector3 hq = match.Buildings.First(building => building.Side == SideId.Cyan && building.Definition == ShippedElarans.Hq).Position;
        Vector3 loose = Enumerable.Range(0, match.Cover!.CellsX * match.Cover.CellsZ).Select(match.Cover.CenterOf).Where(place => !match.IsCeilingHeld(place)).MinBy(place => Vector3.Distance(place, hq));
        output.WriteLine($"{Vector3.Distance(loose, hq)} m from the HQ");
        match.StageComing(0, loose, 120f);

        Assert.True(stage.RunUntil(() => match.IsCeilingHeld(loose), 110f), "Nobody propped it up.");
    }
}
