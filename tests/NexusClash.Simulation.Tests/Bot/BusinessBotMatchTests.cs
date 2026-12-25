using System.Linq;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Economy;
using NexusClash.Simulation.Goods;
using NexusClash.Simulation.Matches;
using NexusClash.Simulation.Runner;
using NexusClash.Simulation.Tests.Shared;
using NexusClash.Simulation.Victory;
using Xunit;

namespace NexusClash.Simulation.Tests.Bot;

/// <summary>Whole matches of Short Economy between Bots: they end by the rules of the mode, and no Bot sits at its Debt limit with Goods to sell.</summary>
[Trait("Category", "Soak")]
public sealed class BusinessBotMatchTests
{
    private static readonly string[] _characters = ["miller", "shark", "gambler", "gossip"];

    [Theory]
    [InlineData(MatchFormat.OneVsOne, 41)]
    [InlineData(MatchFormat.TwoVsTwo, 42)]
    [InlineData(MatchFormat.FreeForAllThree, 43)]
    [InlineData(MatchFormat.FreeForAllFour, 44)]
    public void AMatchBetweenBotsEndsByBuyoutOrAtTheClosingBell(MatchFormat format, int seed)
    {
        SideId[] sides = [.. MatchFormats.Sides(format)];
        MatchRunner runner = BotMatches.Create(seed, format, mode: new DefinitionId("short_economy"), characters: [.. sides.Select(side => new DefinitionId(_characters[((int)side + seed) % 4]))]);
        Match match = runner.Match;
        int[] stuck = new int[sides.Length];
        while (!match.Outcome.IsOver && match.Tick <= match.ClosingBellTick)
        {
            runner.Run(TickRate.TicksPerSecond);
            for (int i = 0; i < sides.Length; i++)
            {
                stuck[i] = IsStuck(match, sides[i]) ? stuck[i] + 1 : 0;
                Assert.True(stuck[i] < 20, $"{sides[i]} has sat at its Debt limit with Goods to sell for {stuck[i]} seconds at {match.Tick}.");
            }
        }

        Assert.Contains(match.Outcome.EndReason, new[] { MatchEndReason.BoughtOut, MatchEndReason.ClosingBell });
    }

    private static bool IsStuck(Match match, SideId side) =>
        !match.IsBranch(side) && !match.IsDefeated(side) && match.BooksOf(side) is { } books && books.Debt > default(Credits) && books.Debt >= match.DebtLimitOf(side)
        && match.Market!.Goods.Any(good => match.Goods.Available(side, GoodsContext.SideWide, good.Id) > 0);
}
