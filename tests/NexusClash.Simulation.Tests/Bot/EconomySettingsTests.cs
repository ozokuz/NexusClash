using System.Linq;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Economy;
using NexusClash.Simulation.Matches;
using NexusClash.Simulation.Runner;
using NexusClash.Simulation.Tests.Shared;
using NexusClash.Simulation.Victory;
using Xunit;

namespace NexusClash.Simulation.Tests.Bot;

/// <summary>What the Host changes about the economy of a match, played by Bots.</summary>
public sealed class EconomySettingsTests
{
    private static readonly DefinitionId _mode = new("short_economy");

    private static MatchDefinitions With(EconomySettings settings)
    {
        MatchDefinitions shipped = ShippedDefinitions.Create();
        return shipped.With(modes: [.. shipped.Modes.Select(mode => mode.Id == _mode ? settings.Apply(mode) : mode)]);
    }

    [Fact]
    public void WithoutClaimsTradersSchemesPatentsAndShocksBotsBuildWithoutStakesAndNothingComes()
    {
        EconomySettings none = new() { HasClaims = false, HasTraders = false, HasSchemes = false, HasPatents = false, HasShocks = false };
        MatchRunner runner = BotMatches.Create(5, catalogue: With(none), mode: _mode);
        Match match = runner.Match;

        runner.Run(4 * 60 * TickRate.TicksPerSecond);

        Assert.All(MatchFormats.Sides(MatchFormat.OneVsOne), side =>
            Assert.True(match.Buildings.Count(building => building.Side == side && match.Definitions.GetBuilding(building.Definition).NeedsClaim) >= 2, $"{side} built hardly anything."));
        Assert.Empty(match.Stakes);
        Assert.Empty(match.Landings);
        Assert.Null(match.BackMarket);
        Assert.Null(match.AuctionHouse);
        Assert.False(match.HasShocks);
    }

    [Fact]
    public void AShorterMatchStartsWithItsCreditsAndClosesOnTimeWithTheLastPricesJustBefore()
    {
        EconomyRecord usual = ShippedDefinitions.Create().ModeOrDefault(_mode).Economy!;
        Match match = BotMatches.CreateMatch(5, catalogue: With(new() { LengthSeconds = 60, OpeningCredits = 1234 }), mode: _mode);

        Assert.Equal(Credits.Of(1234), match.BooksOf(SideId.Cyan)!.Credits);
        EconomySettings longer = new() { LengthSeconds = usual.Buyouts!.ClosingBellSeconds + 300 };
        Assert.Equal(
            usual.Shares!.LatePrices.Select(price => price.FromSeconds + 300),
            longer.Apply(ShippedDefinitions.Create().ModeOrDefault(_mode)).Economy!.Shares!.LatePrices.Select(price => price.FromSeconds));
        TestMatches.RunUntil(match, () => match.Outcome.IsOver, 61);
        Assert.Equal(MatchEndReason.ClosingBell, match.Outcome.EndReason);
    }
}
