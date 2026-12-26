using System.Linq;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.MapGeneration;
using NexusClash.Simulation.Matches;
using NexusClash.Simulation.Tests.Shared;
using NexusClash.Simulation.Tests.Shared.Scenarios;
using Xunit;

namespace NexusClash.Simulation.Tests.Colonies;

/// <summary>Colonies that a player's plan in code (<see cref="ColonyPlayer"/>) grows from the opening of a match to a Capital with nothing but Orders. The output says when each Tier came and what it waited for.</summary>
[Trait("Category", "Soak")]
public sealed class GrowingColonyTests(ITestOutputHelper output)
{
    private static readonly int Minutes = int.Parse(System.Environment.GetEnvironmentVariable("COLONY_MINUTES") ?? "150");

    [Theory]
    [InlineData("forest_world", "elarans", 1)]
    [InlineData("forest_world", "clankers", 1)]
    [InlineData("mineral_planet", "elarans", 1)]
    [InlineData("mineral_planet", "clankers", 1)]
    public void AnOutpostGrowsToACapital(string world, string faction, int seed)
    {
        ColonyPlayer player = new(SideId.Cyan, ColonyPlan.Of(new DefinitionId(faction), new DefinitionId(world)));
        StagedMatch colony = ScenarioBuilder.OnGeneratedMap(seed)
            .WithMapSettings(TestMapSettings.Standard(MapShape.Square, 96, 96) with { ElevationLevels = 0 })
            .InMode(LargeLongMatch.Mode).InWorld(new DefinitionId(world)).WithFactions(new DefinitionId(faction), new DefinitionId(faction == "elarans" ? "clankers" : "elarans"))
            .WithoutFogOfWar().WithDriver(() => player).Build();
        Match match = colony.Match;
        colony.RunFor(180f);
        string last = "";
        for (int same = 0; same < 4 && match.Tick < Minutes * 60 * TickRate.TicksPerSecond && TestTiers.TierOf(match) < LongTiers.Capital; same = player.WaitsFor == last ? same + 1 : 0)
        {
            last = player.WaitsFor;
            colony.RunFor(300f, _ => Assert.Null(match.FindGoodsError()));
            output.WriteLine(player.State());
            output.WriteLine($"  Refused: {string.Join(", ", player.Refused)}");
        }

        foreach ((int tier, long tick, string waited) in player.Reached)
        {
            output.WriteLine($"REACHED {world} {faction} seed {seed}: Tier {tier} after {tick / TickRate.TicksPerSecond / 60f:0.0} min, having waited (minutes) for {waited}");
        }

        Assert.Equal(LongTiers.Capital, TestTiers.TierOf(match));
    }
}
