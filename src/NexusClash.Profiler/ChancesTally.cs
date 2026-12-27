using System;
using System.Collections.Generic;
using System.Linq;
using NexusClash.Simulation;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Events;
using NexusClash.Simulation.Glades;
using NexusClash.Simulation.Matches;
using NexusClash.Simulation.Orders;
using NexusClash.Simulation.Views;

namespace NexusClash.Profiler;

/// <summary>What the Sides of a match did at Map events, in Glades and among neutral peoples, counted while it runs.</summary>
internal sealed class ChancesTally(SideId[] sides)
{
    private static readonly HashSet<MatchOrderKind> _otherOrders =
    [
        MatchOrderKind.OpenGlade, MatchOrderKind.ListenAtGlade, MatchOrderKind.SendSurvey, MatchOrderKind.ForceGlade, MatchOrderKind.ChooseInGlade, MatchOrderKind.CarryBurden, MatchOrderKind.UseBurden,
        MatchOrderKind.SendEnvoy, MatchOrderKind.AskFavour, MatchOrderKind.CallTruce, MatchOrderKind.PostGuardian, MatchOrderKind.UseRelic, MatchOrderKind.BuyClaim, MatchOrderKind.MakeOffer,
    ];

    private static readonly HashSet<MatchOrderKind> _eventOrders =
    [
        MatchOrderKind.DeliverToEvent, MatchOrderKind.FetchFromEvent, MatchOrderKind.AttendEvent, MatchOrderKind.CartsToEvent, MatchOrderKind.ChooseAtEvent, MatchOrderKind.BidAtEvent,
    ];

    private readonly Dictionary<string, int>[] _went = [.. sides.Select(_ => new Dictionary<string, int>())];
    private readonly Dictionary<string, int>[] _won = [.. sides.Select(_ => new Dictionary<string, int>())];
    private readonly Dictionary<string, int>[] _answered = [.. sides.Select(_ => new Dictionary<string, int>())];
    private readonly Dictionary<string, int>[] _orders = [.. sides.Select(_ => new Dictionary<string, int>())];
    private readonly int[] _opened = new int[sides.Length];
    private readonly long[] _paid = new long[sides.Length];
    private readonly Dictionary<string, int> _closed = [];
    private readonly HashSet<SideId> _there = [];
    private readonly ChanceLog _log = new(sides);
    private int _called;
    private MapEventEnd? _last;

    /// <param name="Went">At how many events of each kind it did something.</param>
    /// <param name="Won">At how many it came first, having done something.</param>
    /// <param name="Paid">What events paid it or cost it, in Credits.</param>
    /// <param name="Answered">Which Choices it gave in Glades.</param>
    /// <param name="Opened">How many Glades it opened.</param>
    /// <param name="Orders">Its other Orders in Glades and among peoples.</param>
    /// <param name="Flags">How many peoples fly its flag at the end.</param>
    internal sealed record SideChances(
        Dictionary<string, int> Went, Dictionary<string, int> Won, int Paid, Dictionary<string, int> Answered, int Opened, Dictionary<string, int> Orders, int Renown, int Flags);

    /// <param name="Closed">How many events of each kind closed.</param>
    /// <param name="Called">How many Glades were called.</param>
    /// <param name="Events">Every event in turn.</param>
    /// <param name="Answers">Every answer in a Glade in turn.</param>
    internal sealed record Offered(Dictionary<string, int> Closed, int Called, int Glades, IReadOnlyList<ChanceLog.EventLine> Events, IReadOnlyList<ChanceLog.AnswerLine> Answers);

    /// <summary>True for an Order about an event, a Glade or a people.</summary>
    public static bool IsChance(MatchOrderKind kind) => _eventOrders.Contains(kind) || _otherOrders.Contains(kind);

    /// <summary>Counts an Order of <paramref name="side"/> the match has carried out.</summary>
    public void Count(Match match, SideId side, MatchOrder order)
    {
        int seat = Array.IndexOf(sides, side);
        if (_eventOrders.Contains(order.Kind) && match.CurrentEvent?.Id == order.Target)
        {
            _there.Add(side);
        }
        else if (IsChance(order.Kind))
        {
            Add(_orders[seat], order.Kind.ToString());
        }
    }

    /// <summary>Looks at the match after a tick.</summary>
    public void Note(Match match, IReadOnlyList<TickEvent> events)
    {
        foreach (TickEvent happened in events)
        {
            if (happened is GladeCalled)
            {
                _called++;
            }
            else if (happened is MapEventTurned { IsOver: false })
            {
                _log.Call(match);
            }
            else if (happened is GladeOpened opened && Array.IndexOf(sides, opened.Side) is >= 0 and int opener)
            {
                _opened[opener]++;
            }
            else if (happened is GladeAnswered answered && Array.IndexOf(sides, answered.Side) is >= 0 and int seat && match.FindGlade(answered.Glade) is GladeState glade)
            {
                _log.Answer(match, glade, answered.Side, answered.Choice);
                Add(_answered[seat], $"{match.ContentOf(glade).Id.Value}.{answered.Choice.Value}");
            }
        }

        if (match.LastEvent is MapEventEnd end && !ReferenceEquals(end, _last))
        {
            _last = end;
            Add(_closed, end.Event.Value);
            foreach (SideId side in _there)
            {
                Add(_went[Array.IndexOf(sides, side)], end.Event.Value);
            }

            foreach (MapEventShare share in end.Sides)
            {
                int seat = Array.IndexOf(sides, share.Side);
                _paid[seat] += share.Paid.Hundredths;
                if (share.Rank == 1 && _there.Contains(share.Side))
                {
                    Add(_won[seat], end.Event.Value);
                }
            }

            _log.Close(match, end, end.Sides.Where(share => share.Rank == 1 && _there.Contains(share.Side)).Select(share => share.Side));
            _there.Clear();
        }

        _log.Note(match);
    }

    public SideChances Report(Match match, int seat) => new(
        _went[seat], _won[seat], (int)(_paid[seat] / 100), _answered[seat], _opened[seat], _orders[seat], match.RenownOf(sides[seat]),
        Observer.Observe(match, Viewer.Of(sides[seat])).Peoples.Count(people => people.Flag == sides[seat]));

    public Offered Report(Match match) => new(_closed, _called, match.Glades.Count, _log.Events, _log.Answers);

    private static void Add(Dictionary<string, int> counts, string name) => counts[name] = counts.GetValueOrDefault(name) + 1;
}
