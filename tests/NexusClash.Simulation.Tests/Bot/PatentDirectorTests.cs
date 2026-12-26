using System.Linq;
using System.Numerics;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Economy;
using NexusClash.Simulation.Matches;
using NexusClash.Simulation.Runner;
using NexusClash.Simulation.Tests.Shared;
using Xunit;

namespace NexusClash.Simulation.Tests.Bot;

/// <summary>The choices a Bot makes for its Patents.</summary>
public sealed class PatentDirectorTests
{
    /// <summary>Four Patents do nothing until their owner has chosen something.</summary>
    [Fact]
    public void ABotMakesTheChoicesItsPatentsAskFor()
    {
        Match match = BotMatches.CreateMatch(5, catalogue: TestBots.Definitions(), mode: TestBots.Mode, factions: [new("clankers"), new("elarans")]);
        MatchRunner runner = new(match, [TestBots.Bot(SideId.Cyan), TestBots.Bot(SideId.Orange)], record: false);
        Vector3 HqOf(SideId side) => match.Buildings.First(building => building.Side == side).Position;
        match.AddBuilding(SideId.Cyan, new("metal_factory"), HqOf(SideId.Cyan) + new Vector3(12f, 0f, -12f));
        EntityId smelter = match.AddBuilding(SideId.Orange, new("smelter"), HqOf(SideId.Orange) + new Vector3(-12f, 0f, 12f));
        foreach (string patent in (string[])["makers_mark", "good_enough", "self_winding_engine"])
        {
            match.GivePatent(new(patent), SideId.Orange);
        }

        // It names no brand before somebody of its own saw what its rival makes.
        CardInPlay Of(string patent) => match.CardsInPlay.Single(card => card.Card == new DefinitionId(patent));
        for (int seconds = 0; seconds < 120 && (Of("makers_mark").Named == null || Of("self_winding_engine").Chosen.Count == 0); seconds++)
        {
            runner.Run(TickRate.TicksPerSecond);
        }

        DefinitionId brand = Of("makers_mark").Named!.Value;
        Assert.Contains(match.Buildings, building => building.Side == SideId.Cyan && match.Definitions.RecipesOf(building.Definition).Any(recipe => recipe.Outputs[brand] > 0));
        Assert.NotNull(Of("good_enough").Named);
        Assert.Equal(smelter, Assert.Single(Of("self_winding_engine").Chosen));
    }
}
