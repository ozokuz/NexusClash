using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.Linq;
using NexusClash.Simulation;
using NexusClash.Simulation.Bot;
using NexusClash.Simulation.Buildings;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Economy;
using NexusClash.Simulation.Goods;
using NexusClash.Simulation.Matches;
using NexusClash.Simulation.Orders;
using NexusClash.Simulation.Runner;
using NexusClash.Simulation.Units;
using NexusClash.Simulation.Victory;

namespace NexusClash.Profiler;

/// <summary>Plays <see cref="BalanceMatches"/> jobs in a Match mode that is won on the Market, and says how each match went and ended.</summary>
internal static class BusinessMatches
{
    private const int TicksPerMinute = 60 * TickRate.TicksPerSecond;

    /// <summary>One Side of a match that ended. <paramref name="Worths"/> and <paramref name="Workers"/> have a number for each minute.</summary>
    /// <param name="Holdings">How many Shares of each Seat it holds.</param>
    /// <param name="Dividends">What it owed rivals for the Shares they hold at each settlement, in Credits: a part of what it sold, so more sales cost more.</param>
    /// <param name="LostTo">The Seat that bought it out; null when none did.</param>
    /// <param name="LongestIdleStake">How long a stake of its own stood at most, in seconds.</param>
    /// <param name="LongestStuck">How long it was at most at its Debt limit with something to sell, in seconds.</param>
    internal sealed record SideReport(
        string Faction, string? Character, int[] Worths, int[] Workers, int[] Dividends, int[] Holdings, int? LostTo, float LongestIdleStake, float LongestStuck,
        Dictionary<string, int> Buildings, Dictionary<string, int> Orders, Dictionary<string, int> Refused)
    {
        public DealingsTally.SideDealings? Dealings { get; init; }

        public ChancesTally.SideChances? Chances { get; init; }
    }

    /// <param name="Moved">For each Good, how many a trade put on its Shelf and how many one took off, near enough.</param>
    /// <param name="PatentMinute">When a job's Patent is given, or would be: when the first auction is without <see cref="BalanceMatches.Job.NoAuctions"/>.</param>
    internal sealed record Result(
        string Variant, int Seed, string Mode, bool Teams, int? WinningSeat, long Seconds, string End, float BuyoutSeconds, Dictionary<string, int[]> Moved, double BotMicroseconds, SideReport[] Sides,
        string? Patent, int PatentSeat, int PatentMinute)
    {
        public DealingsTally.Decision? Decision { get; init; }

        public ChancesTally.Offered? Offered { get; init; }
    }

    public static Result Play(BalanceMatches.Job job)
    {
        Match match = BalanceMatches.CreateMatch(job);
        int patentSeconds = BalanceMatches.CatalogueOf(job).ModeOrDefault(new DefinitionId(job.Mode!)).Economy?.Patents?.Lots[0].AtSeconds ?? 0;
        MatchFormat format = job.Format;
        SideId[] sides = [.. MatchFormats.Sides(format)];
        Tally[] tallies = [.. sides.Select(side => new Tally(side))];
        DealingsTally dealings = new(sides);
        ChancesTally chances = new(sides);
        WatchedBots bots = new([.. sides.Select((side, seat) => new MatchBot(side, character: job.Characters is { } characters ? new DefinitionId(characters[seat]) : null))], tallies, dealings, chances, job.Trace);
        MatchRunner runner = new(match, [bots], record: false);
        var moved = match.Market!.Goods.ToDictionary(good => good.Id.Value, _ => new int[2]);
        int[] shelves = [.. match.Market.Goods.Select(good => match.Market.ShelfOf(good.Id))];
        long last = (match.ClosingBellTick ?? 60 * TicksPerMinute) + TicksPerMinute;
        while (match.Tick < last && !match.Outcome.IsOver)
        {
            if (match.Tick == patentSeconds * TickRate.TicksPerSecond && job.Patent is { } patent)
            {
                match.GivePatent(new DefinitionId(patent), sides[job.PatentSeat]);
            }

            TickResult tick = runner.Step();
            NoteTrades(match.Market, shelves, moved);
            dealings.Note(match);
            chances.Note(match, tick.Events);
            foreach (Tally tally in tallies)
            {
                tally.Note(match);
            }

            if (job.Trace && match.Tick % TicksPerMinute == TicksPerMinute - 1)
            {
                Console.Error.WriteLine("   before settling: " + string.Join("; ", sides.Select(side => $"{side} sold for {match.BooksOf(side)!.Sales.Hundredths / 100}, has {match.BooksOf(side)!.Credits.Hundredths / 100}")));
            }

            if (job.Trace && match.Tick % TicksPerMinute == 0)
            {
                Console.Error.WriteLine(Trace.Of(match, sides));
            }
        }

        MatchOutcome outcome = match.Outcome;
        int? winner = outcome is { IsOver: true, WinningTeam: TeamId team } ? Array.FindIndex(sides, side => MatchFormats.TeamOf(format, side) == team) : null;
        float firstBuyout = match.Buyouts.Count > 0 ? (float)TickRate.SecondsOf(match.Buyouts[0].Tick) : -1f;
        return new Result(
            job.Variant, job.Seed, job.Mode!, job.Teams, winner, match.Tick / TickRate.TicksPerSecond, outcome.EndReason.ToString(), firstBuyout, moved,
            bots.Seconds * 1e6 / match.Tick / sides.Length, [.. tallies.Select((tally, seat) => tally.Report(match, sides, job.Characters?[seat]) with { Dealings = dealings.Report(match, seat), Chances = chances.Report(match, seat) })], job.Patent, job.PatentSeat, patentSeconds / 60)
        {
            Decision = dealings.Decide(match),
            Offered = chances.Report(match),
        };
    }

    /// <summary>
    /// Counts what went over each Shelf since the last tick. One piece towards normal is what a Shelf does by itself, so that counts for nothing.
    /// </summary>
    private static void NoteTrades(Market market, int[] shelves, Dictionary<string, int[]> moved)
    {
        for (int i = 0; i < shelves.Length; i++)
        {
            GoodRecord good = market.Goods[i];
            int now = market.ShelfOf(good.Id);
            int change = now - shelves[i];
            bool isDrift = Math.Abs(change) == 1 && Math.Sign(good.NormalShelf - shelves[i]) == change;
            if (change != 0 && !isDrift)
            {
                moved[good.Id.Value][change > 0 ? 0 : 1] += Math.Abs(change);
            }

            shelves[i] = now;
        }
    }

    /// <summary>All the Bots of a match, with a watch on how long they think and on what they order.</summary>
    private sealed class WatchedBots(MatchBot[] bots, Tally[] tallies, DealingsTally dealings, ChancesTally chances, bool trace) : IOrderSource, IOrderSink
    {
        private Match? _match;
        private IOrderSink? _sink;
        private long _ticks;
        private int _seat;

        public double Seconds => (double)_ticks / Stopwatch.Frequency;

        public void Produce(Match match, MatchOrderPhase phase, IOrderSink sink)
        {
            _match = match;
            _sink = sink;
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
            tallies[_seat].Count(order, outcome);
            if (outcome.Rejection == OrderRejection.None)
            {
                dealings.Count(_match!, bots[_seat].Side, order);
                chances.Count(_match!, bots[_seat].Side, order);
            }

            if (trace && order.Kind is not (MatchOrderKind.SetSellLine or MatchOrderKind.SetBuyLine or MatchOrderKind.ClearBuyLine))
            {
                Console.Error.WriteLine($"{TickRate.SecondsOf(_match!.Tick):0.0} {issuer} {order.Kind} {order.Definition} {order.Target} {string.Join(',', order.Units)} {order.Value} -> {outcome.Rejection}");
            }

            return outcome;
        }
    }

    /// <summary>What one Side did, counted while its match runs.</summary>
    private sealed class Tally(SideId side)
    {
        private readonly List<int> _worths = [];
        private readonly List<int> _workers = [];
        private readonly List<int> _dividends = [];
        private readonly Dictionary<string, int> _orders = [];
        private readonly Dictionary<string, int> _refused = [];
        private readonly Dictionary<EntityId, long> _stakes = [];
        private long _longestStake;
        private long _stuck;
        private long _longestStuck;

        /// <summary>Counts <paramref name="order"/> by its kind, and by what was wrong with it when it was refused.</summary>
        public void Count(MatchOrder order, OrderOutcome outcome)
        {
            bool isDone = outcome.Rejection == OrderRejection.None;
            string name = isDone ? order.Kind.ToString() : $"{order.Kind} {outcome.Rejection}";
            Dictionary<string, int> counts = isDone ? _orders : _refused;
            counts[name] = counts.GetValueOrDefault(name) + 1;
        }

        public void Note(Match match)
        {
            foreach (StakeState stake in match.Stakes)
            {
                if (stake.Side == side)
                {
                    _stakes.TryAdd(stake.Id, match.Tick);
                    _longestStake = Math.Max(_longestStake, match.Tick - _stakes[stake.Id]);
                }
            }

            if (match.Tick % TickRate.TicksPerSecond == 0)
            {
                NoteDebt(match);
            }

            if (match.Tick % TicksPerMinute == TicksPerMinute - 1)
            {
                int perMille = match.Mode.Economy!.Shares is { } shares && match.SharesOf(side) is { } own ? shares.DividendPerMille * own.Holders.Count(holder => holder is SideId by && by != side) : 0;
                _dividends.Add((int)(match.BooksOf(side)!.Sales.Hundredths * perMille / 100_000));
            }

            if (match.Tick % TicksPerMinute == 0)
            {
                _worths.Add((int)((match.WorthOf(side)?.Worth.Hundredths ?? 0) / 100));
                _workers.Add(Trace.WorkersOf(match, side).Count);
            }
        }

        private void NoteDebt(Match match)
        {
            bool isStuck = !match.IsBranch(side) && match.BooksOf(side) is SideBooks books && books.Debt.Hundredths > 0 && books.Debt.Hundredths >= match.DebtLimitOf(side).Hundredths
                && match.Market!.Goods.Any(good => match.Goods.Available(side, GoodsContext.SideWide, good.Id) > 0);
            _stuck = isStuck ? _stuck + 1 : 0;
            _longestStuck = Math.Max(_longestStuck, _stuck);
        }

        public SideReport Report(Match match, SideId[] sides, string? character)
        {
            Buyout[] lost = [.. match.Buyouts.Where(buyout => buyout.Side == side)];
            return new SideReport(
                match.FactionOf(side).Id.Value, character, [.. _worths], [.. _workers], [.. _dividends], [.. sides.Select(of => match.SharesOf(of)?.HeldBy(side) ?? 0)],
                lost.Length > 0 ? Array.IndexOf(sides, lost[0].Buyer) : null, (float)TickRate.SecondsOf(_longestStake), _longestStuck,
                match.Buildings.Where(building => building.IsAlive && building.Side == side).GroupBy(building => building.Definition.Value).ToDictionary(group => group.Key, group => group.Count()),
                _orders, _refused);
        }
    }

    /// <summary>What there is to see of a match while it runs, for whoever wants to know why a Bot plays as it does.</summary>
    private static class Trace
    {
        public static List<UnitState> WorkersOf(Match match, SideId side) =>
            [.. match.Units.Concat(match.UnitsInside).Where(unit => unit.IsAlive && unit.Side == side && unit is { Gathering: not null, Builder: not null, Hero: null })];

        public static string Of(Match match, SideId[] sides)
        {
            List<string> lines = [$"== {match.Tick / TicksPerMinute}:00 calls [{string.Join(", ", match.FinalCalls)}] bought [{string.Join(", ", match.Buyouts)}]"];
            foreach (SideId side in sides)
            {
                List<UnitState> workers = WorkersOf(match, side);
                Dictionary<EntityId, int> hands = [];
                foreach (UnitState worker in workers)
                {
                    EntityId place = !worker.Inside.IsNone ? worker.Inside : !worker.Crewing.IsNone ? worker.Crewing : worker.Gathering!.Station;
                    hands[place] = hands.GetValueOrDefault(place) + 1;
                }

                WorthBreakdown? worth = match.WorthOf(side);
                lines.Add(string.Create(CultureInfo.InvariantCulture, $"{side} worth {worth?.Worth.Hundredths / 100} cash {match.BooksOf(side)!.Credits.Hundredths / 100} limit {match.DebtLimitOf(side).Hundredths / 100} claims {match.ClaimsInUseOf(side)}/{match.ClaimsOf(side)} units {match.UnitCountOf(side)}/{match.UnitCapOf(side)} workers {workers.Count} idle {hands.GetValueOrDefault(EntityId.None)} shares [{string.Join(' ', match.SharesOf(side)!.Holders.Select(holder => holder?.ToString() ?? "-"))}]"));
                lines.Add("   " + string.Join(", ", match.Buildings.Where(building => building.IsAlive && building.Side == side).Select(building =>
                    $"{building.Definition}{(building.IsUnderConstruction ? "(site)" : "")}{(building.Works.IsBigger ? "+" : "")}:{building.AutomaticFactory?.Recipe}{(building.AutomaticFactory?.IsPaused == true ? " paused" : "")} x{hands.GetValueOrDefault(building.Id)}")));
                lines.Add("   stock " + string.Join(", ", match.Market!.Goods.Where(good => match.Goods.Available(side, GoodsContext.SideWide, good.Id) > 0).Select(good => $"{good.Id} {match.Goods.Available(side, GoodsContext.SideWide, good.Id)}")));
            }

            lines.Add("   shelves " + string.Join(", ", match.Market!.Goods.Select(good => $"{good.Id} {match.Market.ShelfOf(good.Id)}/{good.NormalShelf}")));
            return string.Join('\n', lines);
        }
    }
}
