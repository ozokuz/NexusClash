using System.Linq;
using NexusClash.Simulation.Bot;
using NexusClash.Simulation.Matches;
using NexusClash.Simulation.Runner;
using NexusClash.Simulation.Tests.Shared;
using Xunit;

namespace NexusClash.Simulation.Tests.Bot;

/// <summary>
/// A Bot playing the Clankers against one playing the Potters (<see cref="TestPotters"/>), from the
/// start to the end of the match. In the Soak category: the default suite covers the Potters' opening
/// and first attack through <see cref="BotFactionTests"/>.
/// </summary>
[Trait("Category", "Soak")]
public sealed class TwoFactionBotMatchTests
{
    private const int MapSeed = 4242;
    private const int MaxMinutes = 40;

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void AMatchBetweenBotsOfTwoFactionsFinishes(bool pottersFirst)
    {
        Match match = pottersFirst
            ? TestPotters.OnGeneratedMap(MapSeed, TestPotters.Potters, TestFactions.Clankers)
            : TestPotters.OnGeneratedMap(MapSeed, TestFactions.Clankers, TestPotters.Potters);
        MatchBot[] bots = [new(SideId.Cyan), new(SideId.Orange)];
        MatchRunner runner = new(match, bots, record: false);

        for (int tick = 0; tick < MaxMinutes * 60 * TickRate.TicksPerSecond && !match.Outcome.IsOver; tick++)
        {
            runner.Step();
        }

        string state = $"{match.Tick / TickRate.TicksPerSecond} s; {string.Join("; ", bots.Select(bot => $"{match.FactionOf(bot.Side).Id}: {bot.LaunchCount} waves, {match.Robots.Count(r => r.IsAlive && r.Side == bot.Side)} Robots, {match.Goods.Available(bot.Side, Simulation.Goods.GoodsContext.SideWide)}"))}";
        TestContext.Current.TestOutputHelper?.WriteLine(state);
        Assert.True(match.Outcome.IsOver, $"No winner: {state}.");
        Assert.All(bots, bot => Assert.True(bot.LaunchCount > 0, $"A Bot never attacked: {state}."));
    }
}
