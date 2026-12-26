using System;
using System.Collections.Generic;
using System.Linq;
using NexusClash.Simulation;
using NexusClash.Simulation.Buildings;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Economy;
using NexusClash.Simulation.Matches;
using NexusClash.Simulation.Orders;
using NexusClash.Simulation.Victory;

namespace NexusClash.Profiler;

/// <summary>What the Sides of a match in business did with Schemes and Patents, and how often a dividend broke one, counted while it runs.</summary>
internal sealed class DealingsTally(SideId[] sides)
{
    /// <summary>A Scheme this long before a buyout may have decided it, in seconds.</summary>
    private const int DecidedWithin = 120;

    private readonly Dictionary<string, int>[] _played = [.. sides.Select(_ => new Dictionary<string, int>())];
    private readonly int[] _exposed = new int[sides.Length];
    private readonly Dictionary<string, int> _boughtBy = [];
    private readonly int[] _broken = new int[sides.Length];
    private readonly (Credits Debt, Credits Limit, long Dividend)[] _before = new (Credits, Credits, long)[sides.Length];
    private readonly List<(long Tick, SideId Sender, SideId Victim, string Scheme)> _hits = [];
    private long _heard = -1;

    /// <param name="Schemes">How often it played each.</param>
    /// <param name="Exposed">How many of them were found out.</param>
    /// <param name="Patents">Those it was the first to own. At the end those of the losers are gone, and a buyer has those of its Branches.</param>
    /// <param name="BrokenByDividends">At how many settlements the dividends it paid to rivals pushed it past its Debt limit.</param>
    internal sealed record SideDealings(Dictionary<string, int> Schemes, int Exposed, string[] Patents, int BrokenByDividends);

    /// <param name="Scheme">A Scheme the winner played on the loser of the last buyout, or on itself, shortly before that; null for none and for a match that went to the Closing Bell.</param>
    /// <param name="PatentsAhead">How many more Patents the winners bought at auction than any other Team.</param>
    internal sealed record Decision(string? Scheme, int PatentsAhead);

    /// <summary>Counts an Order of <paramref name="side"/> the match has carried out.</summary>
    public void Count(Match match, SideId side, MatchOrder order)
    {
        if (order.Kind != MatchOrderKind.PlayScheme || order.Definition is not DefinitionId scheme)
        {
            return;
        }

        Dictionary<string, int> played = _played[Array.IndexOf(sides, side)];
        played[scheme.Value] = played.GetValueOrDefault(scheme.Value) + 1;
        CardTargetKind target = match.Mode.Economy!.FindCard(scheme)!.Target;
        SideId? victim = target is CardTargetKind.RivalSide or CardTargetKind.OwnSide or CardTargetKind.AnySide ? (SideId)order.Value
            : match.TryGetBuilding(order.Target, out BuildingState building) ? building.Side : null;
        if (victim is SideId hit)
        {
            _hits.Add((match.Tick, side, hit, scheme.Value));
        }
    }

    /// <summary>Looks at the match after a tick.</summary>
    public void Note(Match match)
    {
        long heard = _heard;
        foreach (TickerEntry entry in match.Ticker?.Entries ?? [])
        {
            if (entry.Tick > heard && entry is SenderExposed { Side: SideId sender })
            {
                _exposed[Array.IndexOf(sides, sender)]++;
            }

            _heard = Math.Max(_heard, entry.Tick);
        }

        foreach (PatentHolding held in match.AuctionHouse?.Patents ?? [])
        {
            _boughtBy.TryAdd(held.Patent.Value, Array.IndexOf(sides, held.Owner));
        }

        int settlement = match.Mode.Economy!.SettlementSeconds * TickRate.TicksPerSecond;
        for (int i = 0; i < sides.Length && settlement > 0; i++)
        {
            SideBooks books = match.BooksOf(sides[i])!;
            if (match.Tick % settlement == settlement - 1)
            {
                int perMille = match.Mode.Economy.Shares is { } rules && match.SharesOf(sides[i]) is { } shares ? rules.DividendPerMille * shares.Holders.Count(holder => holder is SideId by && by != sides[i]) : 0;
                _before[i] = (books.Debt, match.DebtLimitOf(sides[i]), books.Sales.Hundredths * perMille / 1000);
            }
            else if (match.Tick % settlement == 0 && !match.IsBranch(sides[i]))
            {
                (Credits debt, Credits limit, long dividend) = _before[i];
                bool isBroken = dividend > 0 && debt <= limit && books.Debt > limit && books.Debt.Hundredths - dividend <= limit.Hundredths;
                _broken[i] += isBroken ? 1 : 0;
            }
        }
    }

    public SideDealings Report(Match match, int seat) => new(_played[seat], _exposed[seat], PatentsOf(side => side == sides[seat]), _broken[seat]);

    public Decision Decide(Match match)
    {
        if (match.Outcome is not { IsOver: true, WinningTeam: TeamId winners })
        {
            return new Decision(null, 0);
        }

        TeamId TeamOf(SideId side) => MatchFormats.TeamOf(match.Settings.Format, side);
        string? scheme = null;
        if (match.Outcome.EndReason == MatchEndReason.BoughtOut && match.Buyouts.Count > 0)
        {
            Buyout last = match.Buyouts[^1];
            scheme = _hits.LastOrDefault(hit => TeamOf(hit.Sender) == winners && (hit.Victim == last.Side || hit.Victim == hit.Sender) && last.Tick - hit.Tick <= DecidedWithin * TickRate.TicksPerSecond).Scheme;
        }

        int own = PatentsOf(side => TeamOf(side) == winners).Length;
        int others = sides.Select(TeamOf).Where(team => team != winners).Distinct().Max(team => PatentsOf(side => TeamOf(side) == team).Length);
        return new Decision(scheme, own - others);
    }

    private string[] PatentsOf(Predicate<SideId> isBuyer) => [.. _boughtBy.Where(bought => isBuyer(sides[bought.Value])).Select(bought => bought.Key)];
}
