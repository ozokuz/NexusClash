using System.Collections.Generic;
using System.Linq;
using NexusClash.Simulation.Bot;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Goods;
using NexusClash.Simulation.Matches;
using NexusClash.Simulation.Runner;
using NexusClash.Simulation.Tests.Shared;
using Xunit;

namespace NexusClash.Simulation.Tests.Bot;

/// <summary>
/// Whole matches between Bots of the shipped Factions, each seed in both Seat orders. They must all
/// finish; the test output lists who won, for the win rates. In the Soak category.
/// </summary>
[Trait("Category", "Soak")]
public sealed class ElaranBotMatchTests
{
    private const int MaxMinutes = 60;

    private static readonly int[] _seeds = [4242, 7, 31, 12, 101, 202, 303, 404, 505, 606];

    private sealed record Played(int Seed, bool ElaransFirst, DefinitionId? Winner, string State);

    [Fact]
    public void EveryMatchBetweenElaransAndClankersFinishes()
    {
        (int Seed, bool ElaransFirst)[] runs = [.. _seeds.Select(seed => (seed, false)), .. _seeds.Select(seed => (seed, true))];

        Played[] played = ParallelWork.Run(runs, run => Play(run.Seed, run.ElaransFirst));

        foreach (Played match in played)
        {
            TestContext.Current.TestOutputHelper?.WriteLine($"{(match.Winner is DefinitionId winner ? winner.Value : "nobody")} won: {match.State}");
        }

        TestContext.Current.TestOutputHelper?.WriteLine(
            $"The Elarans won {played.Count(match => !match.ElaransFirst && match.Winner == ShippedElarans.Id)} of {_seeds.Length} in the second Seat and "
            + $"{played.Count(match => match.ElaransFirst && match.Winner == ShippedElarans.Id)} of {_seeds.Length} in the first.");
        Assert.All(played, match => Assert.True(match.Winner != null, $"No winner: {match.State}."));
    }

    private static Played Play(int seed, bool elaransFirst)
    {
        IReadOnlyList<DefinitionId> factions = elaransFirst ? [ShippedElarans.Id, TestFactions.Clankers] : [TestFactions.Clankers, ShippedElarans.Id];
        MatchRunner runner = BotMatches.Create(seed, factions: factions);
        Match match = runner.Match;
        MatchBot[] bots = [.. runner.Sources.OfType<MatchBot>()];
        for (int tick = 0; tick < MaxMinutes * 60 * TickRate.TicksPerSecond && !match.Outcome.IsOver; tick++)
        {
            runner.Step();
        }

        string state = $"seed {seed}, {match.Tick / TickRate.TicksPerSecond} s; "
            + string.Join("; ", bots.Select(bot => $"{match.FactionOf(bot.Side).Id}: {bot.LaunchCount} waves, {match.UnitCountOf(bot.Side)} Units, {match.Goods.Available(bot.Side, GoodsContext.SideWide)}"));
        DefinitionId? winner = match.Outcome is { IsOver: true, WinningTeam: TeamId team }
            ? match.FactionOf(bots.Single(bot => MatchFormats.TeamOf(MatchFormat.OneVsOne, bot.Side) == team).Side).Id
            : null;
        return new Played(seed, elaransFirst, winner, state);
    }
}
