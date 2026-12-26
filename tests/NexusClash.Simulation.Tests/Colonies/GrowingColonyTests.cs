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
    private static readonly int _minutes = int.Parse(System.Environment.GetEnvironmentVariable("COLONY_MINUTES") ?? "150");
    private static readonly int _seed = int.Parse(System.Environment.GetEnvironmentVariable("COLONY_SEED") ?? "1");
    private static readonly string[] _changes = (System.Environment.GetEnvironmentVariable("COLONY_CHANGES") ?? "").Split(';', System.StringSplitOptions.RemoveEmptyEntries);

    [Theory]
    [InlineData("forest_world", "elarans")]
    [InlineData("forest_world", "clankers")]
    [InlineData("mineral_planet", "elarans")]
    [InlineData("mineral_planet", "clankers")]
    public void AnOutpostGrowsToACapital(string world, string faction) => Assert.Equal(LongTiers.Capital, Grow(world, faction, LongTiers.Outpost, LongTiers.Capital));

    /// <summary>Each step by itself, from a colony staged as this player builds one, so that a slow start hides nothing of what comes later.</summary>
    [Theory]
    [InlineData("forest_world", "elarans", LongTiers.Settlement)]
    [InlineData("forest_world", "elarans", LongTiers.Town)]
    [InlineData("forest_world", "clankers", LongTiers.Settlement)]
    [InlineData("forest_world", "clankers", LongTiers.Town)]
    [InlineData("mineral_planet", "elarans", LongTiers.Settlement)]
    [InlineData("mineral_planet", "elarans", LongTiers.Town)]
    [InlineData("mineral_planet", "clankers", LongTiers.Settlement)]
    [InlineData("mineral_planet", "clankers", LongTiers.Town)]
    public void AColonyGrowsToTheNextTier(string world, string faction, int from) => Assert.Equal(from + 1, Grow(world, faction, from, from + 1));

    /// <summary>The other world doesn't have every recipe and Good: there a change says nothing.</summary>
    private static MatchDefinitions Changed(MatchDefinitions shipped, string change) =>
        (change.StartsWith("recipes.", System.StringComparison.Ordinal) && !shipped.TryGetRecipe(new DefinitionId(change.Split('.')[1]), out _))
        || (change.StartsWith("goods.", System.StringComparison.Ordinal) && !shipped.Goods.Any(good => good.Id == new DefinitionId(change.Split('.')[1]))) ? shipped : DefinitionOverrides.With(shipped, [change]);

    private int Grow(string world, string faction, int from, int to)
    {
        ColonyPlayer player = new(SideId.Cyan, ColonyPlan.Of(new DefinitionId(faction), new DefinitionId(world)));
        ScenarioBuilder builder = ScenarioBuilder.OnGeneratedMap(_seed).WithChangedDefinitions(shipped => _changes.Aggregate(shipped, Changed))
            .WithMapSettings(TestMapSettings.Standard(MapShape.Square, 96, 96) with { ElevationLevels = 0 })
            .InMode(LargeLongMatch.Mode).InWorld(new DefinitionId(world)).WithFactions(new DefinitionId(faction), new DefinitionId(faction == "elarans" ? "clankers" : "elarans"))
            .WithoutFogOfWar().WithDriver(() => player);
        if (from > LongTiers.Outpost)
        {
            builder.WithStep(match => player.Stage(match, from));
        }

        StagedMatch colony = builder.Build();
        Match match = colony.Match;
        colony.RunFor(from > LongTiers.Outpost ? 1f : 180f);
        string last = "";
        for (int same = 0; same < 6 && match.Tick < _minutes * 60 * TickRate.TicksPerSecond && TestTiers.TierOf(match) < to; same = player.WaitsFor == last ? same + 1 : 0)
        {
            last = player.WaitsFor;
            colony.RunFor(300f, _ => Assert.Null(match.FindGoodsError()));
            output.WriteLine(player.State());
            output.WriteLine($"  Refused: {string.Join(", ", player.Refused)}");
        }

        output.WriteLine($"LAST {world} {faction} seed {_seed} from {from}: {player.State().ReplaceLineEndings(" ")}");
        output.WriteLine($"LASTREFUSED {world} {faction} seed {_seed} from {from}: {string.Join(", ", player.Refused)}");
        foreach ((int tier, long tick, string waited) in player.Reached)
        {
            output.WriteLine($"REACHED {world} {faction} seed {_seed} from {from}: Tier {tier} after {tick / TickRate.TicksPerSecond / 60f:0.0} min, having waited (minutes) for {waited}");
        }

        output.WriteLine($"SINCE {world} {faction} seed {_seed} from {from}: at {match.Tick / TickRate.TicksPerSecond / 60f:0.0} min, waiting (minutes) for {player.Waited}");
        return TestTiers.TierOf(match);
    }
}
