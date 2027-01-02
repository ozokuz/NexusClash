using System.Collections.Generic;
using System.Linq;
using NexusClash.Simulation.Bot;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Goods;
using NexusClash.Simulation.Matches;
using NexusClash.Simulation.Runner;

namespace NexusClash.Simulation.Tests.Shared;

/// <summary>Whole matches between Bots, played to the end.</summary>
internal static class BotDuels
{
    private const int MaxMinutes = 60;

    /// <summary>The Map seeds <c>tools/balance.py</c> takes win rates over too.</summary>
    public static IReadOnlyList<int> Seeds { get; } = [4242, 7, 31, 12, 101, 202, 303, 404, 505, 606];

    /// <summary>One match: the Seat that won, null when nobody did in time, and how it stood at the end.</summary>
    internal sealed record Played(IReadOnlyList<DefinitionId> Factions, int? WinningSeat, string State)
    {
        public DefinitionId? Winner => WinningSeat is int seat ? Factions[seat] : null;
    }

    public static Played Play(int seed, MatchFormat format, IReadOnlyList<DefinitionId> factions, DefinitionId? environment = null)
    {
        MatchRunner runner = BotMatches.Create(seed, format, environment: environment, factions: factions);
        Match match = runner.Match;
        MatchBot[] bots = [.. runner.Sources.OfType<MatchBot>()];
        for (int tick = 0; tick < MaxMinutes * 60 * TickRate.TicksPerSecond && !match.Outcome.IsOver; tick++)
        {
            runner.Step();
        }

        string state = $"{match.Environment.Id}, {format}, seed {seed}, {match.Tick / TickRate.TicksPerSecond} s; "
            + string.Join("; ", bots.Select(bot => $"{match.FactionOf(bot.Side).Id}: {bot.LaunchCount} waves, {match.UnitCountOf(bot.Side)} Units, {match.Goods.Available(bot.Side, GoodsContext.SideWide)}"));
        int? winner = match.Outcome is { IsOver: true, WinningTeam: TeamId team }
            ? System.Array.FindIndex(bots, bot => MatchFormats.TeamOf(format, bot.Side) == team)
            : null;
        return new Played([.. bots.Select(bot => match.FactionOf(bot.Side).Id)], winner, state);
    }
}
