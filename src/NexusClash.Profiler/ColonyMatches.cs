using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using NexusClash.Simulation;
using NexusClash.Simulation.Bot;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Matches;
using NexusClash.Simulation.Orders;
using NexusClash.Simulation.Runner;
using NexusClash.Simulation.Units;
using NexusClash.Simulation.Victory;

namespace NexusClash.Profiler;

/// <summary>Plays <see cref="BalanceMatches"/> jobs in a Match mode of colonies, whose Bots have levels, and says how each match ended and what its Bots did at Map events, in Glades and among peoples.</summary>
internal static class ColonyMatches
{
    private const int TicksPerMinute = 60 * TickRate.TicksPerSecond;

    /// <param name="Character">Its level; null for the usual one.</param>
    /// <param name="Workers">How many it had, for each minute.</param>
    /// <param name="Refused">Orders of the kinds <see cref="ChancesTally"/> counts that the match refused, and why.</param>
    internal sealed record SideReport(string Faction, string? Character, int[] Workers, int[] Fighters, int Tier, Dictionary<string, int> Refused, ChancesTally.SideChances Chances);

    internal sealed record Result(
        string Variant, int Seed, string Mode, bool Teams, int? WinningSeat, long Seconds, string End, double BotMicroseconds, double TickMicroseconds, SideReport[] Sides, ChancesTally.Offered Offered);

    public static Result Play(BalanceMatches.Job job)
    {
        Match match = BalanceMatches.CreateMatch(job);
        SideId[] sides = [.. MatchFormats.Sides(job.Format)];
        ChancesTally chances = new(sides);
        Dictionary<string, int>[] refused = Array.ConvertAll(sides, _ => new Dictionary<string, int>());
        List<int>[] workers = Array.ConvertAll(sides, _ => new List<int>());
        List<int>[] fighters = Array.ConvertAll(sides, _ => new List<int>());
        WatchedBots bots = new([.. sides.Select((side, seat) => new MatchBot(side, character: job.Characters is { } characters ? new DefinitionId(characters[seat]) : null))], chances, refused, job.Trace);
        MatchRunner runner = new(match, [bots], record: false);
        long begin = Stopwatch.GetTimestamp();
        while (match.Tick < (long)job.Minutes * TicksPerMinute && !match.Outcome.IsOver)
        {
            chances.Note(match, runner.Step().Events);
            for (int seat = 0; seat < sides.Length && match.Tick % TicksPerMinute == 1; seat++)
            {
                UnitState[] alive = [.. match.Units.Concat(match.UnitsInside).Where(unit => unit.IsAlive && unit.Side == sides[seat])];
                workers[seat].Add(alive.Count(unit => unit.Gathering != null));
                fighters[seat].Add(alive.Count(unit => unit is { Gathering: null, Weapon: not null }));
            }
        }

        double all = Stopwatch.GetElapsedTime(begin).TotalMicroseconds / match.Tick;
        MatchOutcome outcome = match.Outcome;
        int? winner = outcome is { IsOver: true, WinningTeam: TeamId team } ? Array.FindIndex(sides, side => MatchFormats.TeamOf(job.Format, side) == team) : null;
        return new Result(
            job.Variant, job.Seed, job.Mode!, job.Teams, winner, match.Tick / TickRate.TicksPerSecond, outcome.IsOver ? outcome.EndReason.ToString() : "GivenUp", bots.Seconds * 1e6 / match.Tick / sides.Length, all,
            [.. sides.Select((side, seat) => new SideReport(
                match.FactionOf(side).Id.Value, job.Characters?[seat], [.. workers[seat]], [.. fighters[seat]], match.ProgressOf(side).Tier, refused[seat], chances.Report(match, seat)))],
            chances.Report(match));
    }

    /// <summary>All the Bots of a match, with a watch on how long they think and on what they order.</summary>
    private sealed class WatchedBots(MatchBot[] bots, ChancesTally chances, Dictionary<string, int>[] refused, bool trace) : IOrderSource, IOrderSink
    {
        private Match? _match;
        private IOrderSink? _sink;
        private long _ticks;
        private int _seat;

        public double Seconds => (double)_ticks / Stopwatch.Frequency;

        public void Produce(Match match, MatchOrderPhase phase, IOrderSink sink)
        {
            (_match, _sink) = (match, sink);
            long start = Stopwatch.GetTimestamp();
            for (_seat = 0; _seat < bots.Length; _seat++)
            {
                bots[_seat].Produce(match, phase, this);
            }

            _ticks += Stopwatch.GetTimestamp() - start;
        }

        public OrderOutcome Submit(SideId issuer, MatchOrder order)
        {
            OrderOutcome outcome = _sink!.Submit(issuer, order);
            if (!ChancesTally.IsChance(order.Kind))
            {
                return outcome;
            }

            string what = $"{order.Kind} {outcome.Rejection}";
            if (outcome.Applied)
            {
                chances.Count(_match!, issuer, order);
            }
            else
            {
                refused[_seat][what] = refused[_seat].GetValueOrDefault(what) + 1;
            }

            if (trace)
            {
                string where = _match!.EventOf(order.Target)?.Event.Value ?? _match.Peoples.FirstOrDefault(people => people.Id == order.Target)?.Event.Value ?? $"{order.Target.Value}";
                Console.Error.WriteLine($"{TickRate.SecondsOf(_match.Tick),6:0} {issuer,-7} {what,-34} {where} x{order.Units.Count} {order.Definition?.Value} {order.Value}");
            }

            return outcome;
        }
    }
}
