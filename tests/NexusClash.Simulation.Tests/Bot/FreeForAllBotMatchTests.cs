using System;
using System.Linq;
using NexusClash.Simulation.Bot;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Goods;
using NexusClash.Simulation.MapGeneration;
using NexusClash.Simulation.Matches;
using NexusClash.Simulation.Navigation;
using NexusClash.Simulation.Orders;
using NexusClash.Simulation.Runner;
using NexusClash.Simulation.Tests.Shared;
using Xunit;

namespace NexusClash.Simulation.Tests.Bot;

/// <summary>
/// Each Bot marches on the nearest enemy Side it can reach and moves on once that Side is Defeated,
/// so a four-Bot free-for-all plays to its end with one Side standing.
/// A forty-minute marathon, in the Soak category: the default suite covers its stages through
/// <see cref="LateGameAssaultStageTests"/> and <see cref="BotDecisionTests"/>.
/// </summary>
[Trait("Category", "Soak")]
public sealed class FreeForAllBotMatchTests
{
    // A Map whose Bots finish well inside the limit. On some Maps the Raw resources run out before
    // one Side stands, and the last Bots can no longer build armies.
    private const int MapSeed = 11;
    private const int MaxMinutes = 40;

    [Fact]
    public void AFourBotFreeForAllEndsWithASingleSideStanding()
    {
        MatchRunner runner = RichFreeForAllFour();
        Match match = runner.Match;

        for (int tick = 0; tick < MaxMinutes * 60 * TickRate.TicksPerSecond && !match.Outcome.IsOver; tick++)
        {
            runner.Step();
        }

        Assert.True(match.Outcome.IsOver, $"The free-for-all stalled: no winner after {MaxMinutes} minutes.");
        Assert.False(match.Outcome.IsDraw);
        SideId[] standing = [.. MatchFormats.Sides(MatchFormat.FreeForAllFour).Where(side => !match.IsDefeated(side))];
        SideId winner = Assert.Single(standing);
        Assert.Equal(MatchFormats.TeamOf(MatchFormat.FreeForAllFour, winner), match.Outcome.WinningTeam);
        Assert.Contains(match.Buildings, b => b.Side == winner && b.IsAlive && !b.IsUnderConstruction && b.Definition == TestMatches.Hq);
    }

    /// <summary>
    /// A four-Bot free-for-all on the Standard Map with twice the starting Goods and half again the
    /// Deposit Yield, so the Bots fight early, as the game's Plentiful and Rich settings make it.
    /// </summary>
    private static MatchRunner RichFreeForAllFour()
    {
        const MatchFormat format = MatchFormat.FreeForAllFour;
        GeneratedMap map = MapGenerator.Generate(TestMapSettings.Default, MapSeed, TestMapRules.Shipped() with { Format = format }).Map
            ?? throw new InvalidOperationException($"Seed {MapSeed} made no {format} Map.");
        MatchDefinitions definitions = ShippedDefinitions.Create();
        var start = GoodAmounts.From(definitions.Rules.StartingStockpile);
        MatchStartSettings settings = new(format, MapSeed)
        {
            Map = map,
            SidesKnowingEnemyHqs = MatchFormats.Sides(format),
            StartingStockpile = new GoodAmounts(start.Wood * 2, start.Ore * 2, start.Crystal * 2, start.Metal * 2, start.Ammo * 2),
            DepositYieldMultiplier = 1.5f,
        };
        Match match = new(settings, definitions, new DotRecastPathfinder(map.Terrain));
        IOrderSource[] bots = [.. MatchFormats.Sides(format).Select(side => (IOrderSource)new MatchBot(side))];
        return new MatchRunner(match, bots, record: false);
    }
}
