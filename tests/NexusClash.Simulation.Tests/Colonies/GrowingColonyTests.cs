using System.Linq;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.MapGeneration;
using NexusClash.Simulation.Matches;
using NexusClash.Simulation.Tests.Shared;
using NexusClash.Simulation.Tests.Shared.Scenarios;
using Xunit;

namespace NexusClash.Simulation.Tests.Colonies;

/// <summary>Colonies that a player's plan in code (<see cref="ColonyPlayer"/>) grows from the opening of a match to a Capital with nothing but Orders. The output says when each Tier came and what it waited for. <c>COLONY_MINUTES</c>, <c>COLONY_SEED</c> and <c>COLONY_CHANGES</c>, separated by semicolons, play it with other numbers.</summary>
[Trait("Category", "Soak")]
public sealed class GrowingColonyTests(ITestOutputHelper output)
{
    private static readonly int Minutes = int.Parse(System.Environment.GetEnvironmentVariable("COLONY_MINUTES") ?? "150");
    private static readonly int Seed = int.Parse(System.Environment.GetEnvironmentVariable("COLONY_SEED") ?? "1");
    private static readonly string[] Changes = (System.Environment.GetEnvironmentVariable("COLONY_CHANGES") ?? "").Split(';', System.StringSplitOptions.RemoveEmptyEntries);

    [Theory]
    [InlineData("forest_world", "elarans")]
    [InlineData("forest_world", "clankers")]
    [InlineData("mineral_planet", "elarans")]
    [InlineData("mineral_planet", "clankers")]
    public void AnOutpostGrowsToACapital(string world, string faction)
    {
        ColonyPlayer player = new(SideId.Cyan, ColonyPlan.Of(new DefinitionId(faction), new DefinitionId(world)));
        StagedMatch colony = ScenarioBuilder.OnGeneratedMap(Seed).WithChangedDefinitions(shipped => DefinitionOverrides.With(shipped, Changes))
            .WithMapSettings(TestMapSettings.Standard(MapShape.Square, 96, 96) with { ElevationLevels = 0 })
            .InMode(LargeLongMatch.Mode).InWorld(new DefinitionId(world)).WithFactions(new DefinitionId(faction), new DefinitionId(faction == "elarans" ? "clankers" : "elarans"))
            .WithoutFogOfWar().WithDriver(() => player).Build();
        Match match = colony.Match;
        colony.RunFor(180f);
        string last = "";
        System.Numerics.Vector3 hq = match.GetBuilding(match.TierStateOf(SideId.Cyan)!.Hq).Position;
        output.WriteLine("DEPOSITS " + string.Join("; ", match.Deposits.GroupBy(d => d.Good).Select(g => $"{g.Key} {g.Count()}x{g.First().RemainingYield} {g.First().Kind} at {string.Join(",", g.Select(d => (int)(d.Position - hq).Length()).Order().Take(12))}")));
        for (int same = 0; same < 6 && match.Tick < Minutes * 60 * TickRate.TicksPerSecond && TestTiers.TierOf(match) < LongTiers.Capital; same = player.WaitsFor == last ? same + 1 : 0)
        {
            last = player.WaitsFor;
            colony.RunFor(300f, _ => Assert.Null(match.FindGoodsError()));
            output.WriteLine(player.State());
            output.WriteLine($"  Refused: {string.Join(", ", player.Refused)}");
        }

        output.WriteLine($"LAST {world} {faction} seed {Seed}: {player.State().ReplaceLineEndings(" ")}");
        output.WriteLine($"LASTREFUSED {world} {faction} seed {Seed}: {string.Join(", ", player.Refused)}");
        foreach ((int tier, long tick, string waited) in player.Reached)
        {
            output.WriteLine($"REACHED {world} {faction} seed {Seed}: Tier {tier} after {tick / TickRate.TicksPerSecond / 60f:0.0} min, having waited (minutes) for {waited}");
        }

        Assert.Equal(LongTiers.Capital, TestTiers.TierOf(match));
    }
}
