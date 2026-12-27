using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using NexusClash.Simulation.Buildings;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Events;
using NexusClash.Simulation.MapGeneration;
using NexusClash.Simulation.Navigation;
using NexusClash.Simulation.Units;
using NexusClash.Simulation.Views;

namespace NexusClash.Simulation.Matches;

/// <summary>
/// The Map events of a mode that has them (<see cref="MapEventsRecord"/>). The deck is shuffled when the match is made. One event is on at a time: when it is over the next is planned, with its place and its
/// times, and stays a secret until its Rumour. All draws come from streams of their own made from the Event seed, so nothing else that happens in the match changes what comes. A mode without events holds and
/// walks none of this. What one does at an event is a <see cref="Contest"/>, what it brings an <see cref="EventEffect"/>.
/// </summary>
public sealed partial class Match
{
    private readonly List<ReservedPlace> _eventGrounds = [];
    private readonly Dictionary<DefinitionId, CardRecord> _eventCards = [];
    private readonly List<DefinitionId> _playedEvents = [];

    /// <summary>The Sides of the Team that came first last time: they hear nothing of the next event before its Call.</summary>
    private readonly List<SideId> _lastEventWinners = [];

    /// <summary>The cards of the match from the top. It follows from the settings, so it is no state.</summary>
    private ValueList<MapEventRecord> _deck = [];

    private MapEventRun? _event;

    /// <summary>The one that is over but goes on, as its contest isn't decided (<see cref="MapEventRecord.StaysOpen"/>). It only takes Goods.</summary>
    private MapEventRun? _leftOpen;
    private MapEventEnd? _lastEvent;

    /// <summary>The tick in which the next event is planned, while there is none.</summary>
    private long _planEventAt;

    private MapEventsRecord? EventRules => Mode.Events;

    /// <summary>The places of the Map that are kept free for events, set by set. Everyone knows them from the start, and nobody can build there.</summary>
    public IReadOnlyList<ReservedPlace> GroundsForEvents => _eventGrounds;

    /// <summary>The event that is planned or open. Who may know of it says <see cref="KnowsEvent(SideId)"/>.</summary>
    internal MapEventRun? CurrentEvent => _event;

    /// <summary>The event that is over but still takes Goods; null when there is none.</summary>
    internal MapEventRun? LeftOpenEvent => _leftOpen;

    /// <summary>The events that are over, in the order they came.</summary>
    internal IReadOnlyList<DefinitionId> PlayedEvents => _playedEvents;

    /// <summary>How the last event ended; null before one did.</summary>
    internal MapEventEnd? LastEvent => _lastEvent;

    /// <summary>The cards of the match in the order they are drawn: a secret.</summary>
    internal IReadOnlyList<MapEventRecord> EventDeck => _deck;

    /// <summary>True when <paramref name="side"/> has heard of the event that is coming or open.</summary>
    internal bool KnowsEvent(SideId side) => _event is MapEventRun run && HasHeardOf(side, EventRules!.IsCallOnly || _lastEventWinners.Contains(side) ? run.CallAt : run.RumourAt);

    /// <summary>The same for all the Sides that the Seat of <paramref name="seat"/> gives Orders for. A Spectator, null, hears the Rumour with everybody: who watches may talk.</summary>
    internal bool SeatKnowsEvent(SideId? seat) => _event is MapEventRun run
        && (_tick >= run.CallAt || (seat is SideId player ? _sides.Any(side => Control.MayOrder(player, side) && KnowsEvent(side)) : _tick >= (EventRules!.IsCallOnly ? run.CallAt : run.RumourAt)));

    /// <summary>Adds a ground for events that is fair for everyone at the cells nearest <paramref name="position"/>, for a match without a Map.</summary>
    public void AddEventGround(Vector3 position, int cells)
    {
        Vector2 size = new(cells * BuildGrid.CellSize);
        _eventGrounds.Add(new ReservedPlace(default, _eventGrounds.Count, PlaceSharing.Everyone, [.. _sides], BuildGrid.SnapFootprint(position, size), size));
    }

    private void OpenMapEvents()
    {
        if (EventRules is not MapEventsRecord rules)
        {
            return;
        }

        if (Settings.Map is GeneratedMap map)
        {
            _eventGrounds.AddRange(map.Reserved.Where(place => rules.Grounds.Any(grounds => grounds.Use == place.Use) || rules.ClosedRamp?.Use == place.Use));
        }

        CloseRamp();

        _storiesThatFit = HasTimeForStory(rules) ? [.. rules.StoriesFor(Environment.Id, Settings.Format).Select(story => story.First)] : [];

        // One whose own place this Map lacks can't come, and everybody can see that.
        _deck = [.. rules.Shuffled(Environment.Id, Settings.Format, Settings.EventSeed, HasTimeForStory(rules)).Where(each => each.Use == null || Settings.Map == null || _eventGrounds.Exists(ground => ground.Use == each.Use))];
        foreach (CardRecord card in _deck.SelectMany(each => each.Cards))
        {
            _eventCards.Add(card.Id, card);
        }
    }

    /// <summary>Plans the next event while there is none, opens the one whose Call it is, and closes the one whose time is up or that is decided.</summary>
    private void TickMapEvents()
    {
        if (EventRules is not MapEventsRecord rules)
        {
            return;
        }

        if (_event is MapEventRun planned && _tick < planned.RumourAt - LongestHeadStart() && !planned.Grounds.TrueForAll(ground => IsAlive(_eventGrounds[ground])))
        {
            // Nobody has heard of it, and somebody it was for is out: another place, or another event.
            _event = null;
            _planEventAt = _tick;
        }

        if (_event == null && _tick >= _planEventAt && !NobodyComes)
        {
            _event = PlanEvent(rules);
            _planEventAt = _tick + TicksOf(rules.Times.EverySeconds);
        }

        if (_leftOpen is { Contest: Contest left } old)
        {
            DropLostEventPosts();
            Hosted(old, () => left.Tick(this));
            if (left.IsDecided)
            {
                CloseEvent(rules.Get(old.Event), old, Hosted(old, () => left.Result(this)));
            }
        }

        TickDeliveries();
        TickEventCountry();
        TickPeoples();
        Foresee();
        TickStory();
        if (_event is not MapEventRun run || _tick < run.CallAt)
        {
            return;
        }

        bool isCall = run.Contest == null;
        Contest contest = run.Contest ??= rules.Get(run.Event).Contest.Create();
        if (isCall)
        {
            BeginStory(run);
            Hosted(run, () => contest.Open(this));
            _tickEvents.Add(new MapEventTurned(_tick, SideId.Neutral, PlaceOf(run), run.Event, IsOver: false));
            AskForHelp(run);
        }

        DropLostEventPosts();
        TickFetches();
        Hosted(run, () => contest.Tick(this));
        if (_tick >= run.CloseAt || contest.IsDecided)
        {
            Hosted(run, () => contest.Close(this));
            CloseEvent(rules.Get(run.Event), run, Hosted(run, () => contest.Result(this)));
        }
    }

    private void CloseEvent(MapEventRecord record, MapEventRun run, ContestResult result)
    {
        _eventGains.Clear();
        Contest contest = run.Contest!;
        SettlePromises(run);
        ContestView shown = Hosted(run, () => contest.View(this, null));
        foreach (EventEffect effect in (result.Standings.Count > 0 ? record.Rewards : []).Concat(result.Standings.Count == 0 || result.IsFailed ? record.Unanswered : []))
        {
            Hosted(run, () => effect.Apply(this, result));
        }

        bool isLate = run == _leftOpen;
        bool goesOn = !isLate && record.StaysOpen && contest.GoesOn;
        if (isLate)
        {
            _leftOpen = null;
        }
        else
        {
            _event = null;
            _planEventAt = _tick;
            _playedEvents.Add(run.Event);
            _leftOpen = goesOn ? run : _leftOpen;
        }

        _lastEvent = new MapEventEnd(run.Event, _tick, [.. result.Standings.Select(standing =>
        {
            EventGain gain = _eventGains.GetValueOrDefault(standing.Side);
            return new MapEventShare(standing.Side, standing.Score, standing.Rank, gain.Paid, gain.Goods, gain.Claims, gain.Renown + contest.RenownOf(standing.Side));
        })], shown);
        if (!goesOn)
        {
            TurnStory(run);
        }

        _eventGains.Clear();
        EndDeliveries();
        _tickEvents.Add(new MapEventTurned(_tick, SideId.Neutral, PlaceOf(run), run.Event, IsOver: true));
        if (!goesOn)
        {
            EndRings(run);
            SendCartsOff(run.Id);
        }

        if (isLate)
        {
            SendWalkersAway(_long?.LeftWalkers ?? []);
            EndPosts();
            return;
        }

        NoteAnswer(record, goesOn || (result.Standings.Count > 0 && !result.IsFailed));
        if (goesOn && _long != null)
        {
            _long.LeftWalkers.AddRange(_eventWalkers);
            _eventWalkers.Clear();
        }

        SendWalkersAway(_eventWalkers);
        EndPosts();
        _lastEventWinners.Clear();
        if (goesOn)
        {
            return;
        }

        TeamId[] first = [.. result.Standings.Where(standing => standing.Rank == 1).Select(standing => TeamOf(standing.Side)).Distinct()];

        // Two that did equally well both hear it last, but never everybody: that would be no head start for anyone.
        _lastEventWinners.AddRange(_sides.Where(side => first.Contains(TeamOf(side))));
        if (_sides.All(side => IsOutOfPlay(side) || _lastEventWinners.Contains(side)))
        {
            _lastEventWinners.Clear();
        }
    }

    /// <summary>The Workers of each of <paramref name="group"/>, which was just bought or is out, stop what they do for the open event, and its contest hears of it.</summary>
    private void LeaveMapEvent(List<SideId> group)
    {
        LeavePeoples(group);
        foreach (DeliveryErrand errand in _deliveryErrands.ToArray())
        {
            if (group.Contains(errand.Side) && _unitsById.TryGetValue(errand.Unit, out UnitState? unit))
            {
                DropDelivery(errand.Unit);
                unit.Mover.Stop(this);
            }
        }

        foreach (EventPost post in _eventPosts.ToArray())
        {
            if (group.Contains(post.Side) && _unitsById.TryGetValue(post.Unit, out UnitState? unit))
            {
                DropPost(post.Unit);
                unit.Mover.Stop(this);
            }
        }

        foreach (FetchErrand errand in _fetchErrands.ToArray())
        {
            if (group.Contains(errand.Side) && _unitsById.TryGetValue(errand.Unit, out UnitState? unit))
            {
                DropFetch(errand.Unit);
                unit.Mover.Stop(this);
            }
        }

        foreach (SideId side in group)
        {
            foreach (MapEventRun? run in new[] { _event, _leftOpen })
            {
                if (run?.Contest is Contest contest)
                {
                    Hosted(run, () => contest.Leave(this, side));
                }
            }

            if (IsOutOfPlay(side))
            {
                _story?.Leave(this, side);
            }
        }
    }

    /// <summary>The topmost card that wasn't played yet and can be now, with its place and its times; null when there is none.</summary>
    private MapEventRun? PlanEvent(MapEventsRecord rules)
    {
        var random = MatchRandom.ForMapEvent(Settings.EventSeed, _playedEvents.Count + 1);
        IEnumerable<MapEventRecord> cards = _deck.OrderByDescending(TurnOf).ThenByDescending(IsBack);
        if (StepOfStory(_playedEvents.Count) is MapEventRecord step)
        {
            cards = cards.Prepend(step);
        }
        else if (StepOfStory(int.MaxValue) is MapEventRecord later)
        {
            // When nothing else is left to come, the story doesn't wait for it.
            cards = cards.Append(later);
        }

        foreach (MapEventRecord record in cards)
        {
            if (MayCome(record) && record.Contest.CanOpen(this) && CallAtOf(rules, record) is long callAt && ChooseGrounds(record, random) is List<int> grounds)
            {
                return new MapEventRun(AllocateId(), record.Id, grounds, RumourOf(record, callAt), callAt, CloseOf(record, callAt), random);
            }
        }

        return null;
    }

    /// <summary>One set of places of the first kind <paramref name="record"/> can use, as far as those it is for still play; null when the Map has none.</summary>
    private List<int>? ChooseGrounds(MapEventRecord record, MatchRandom random)
    {
        if (record.Places.Count == 0)
        {
            return [];
        }

        if (record.MostPlaces > 0)
        {
            return ChooseRoute(record, random);
        }

        foreach (PlaceSharing sharing in record.Places)
        {
            int[] sets = [.. _eventGrounds.Where(ground => ground.Sharing == sharing && IsFor(record, ground) && IsAlive(ground)).Select(ground => ground.Set).Distinct()];
            if (sets.Length > 0)
            {
                int set = random.Pick(sets);
                return [.. Enumerable.Range(0, _eventGrounds.Count).Where(i => _eventGrounds[i].Set == set && IsAlive(_eventGrounds[i]))];
            }
        }

        return null;
    }

    /// <summary>Whole sets of any kind that <paramref name="record"/> can use, up to as many places as it wants, as a way through all of them that ends at one that is fair for everyone; one whole set where the Map has no such place; null when that comes to too few.</summary>
    private List<int>? ChooseRoute(MapEventRecord record, MatchRandom random)
    {
        List<int> ends = [.. Enumerable.Range(0, _eventGrounds.Count).Where(i => _eventGrounds[i].Sharing == PlaceSharing.Everyone && IsFor(record, _eventGrounds[i]))];
        if (ends.Count == 0)
        {
            // Between neighbours rather than beside each HQ: those are the ones to quarrel about.
            List<int>? whole = _eventGrounds.Where(ground => record.Places.Contains(ground.Sharing) && IsFor(record, ground)).GroupBy(ground => ground.Set).OrderByDescending(set => set.First().Sharing)
                .Where(set => set.Count() >= record.LeastPlaces && set.Count() <= record.MostPlaces && set.All(IsAlive)).Select(set => set.Select(ground => _eventGrounds.IndexOf(ground)).ToList()).FirstOrDefault();
            return whole == null ? null : InOneWalk(random.Pick(whole), whole);
        }

        int end = random.Pick(ends);
        List<int> sets = [.. _eventGrounds.Where(ground => record.Places.Contains(ground.Sharing) && IsFor(record, ground) && ground.Set != _eventGrounds[end].Set).Select(ground => ground.Set).Distinct()];
        List<int> chosen = [];
        while (sets.Count > 0)
        {
            int set = random.Pick(sets);
            sets.Remove(set);
            int[] places = [.. Enumerable.Range(0, _eventGrounds.Count).Where(i => _eventGrounds[i].Set == set)];
            if (chosen.Count + places.Length < record.MostPlaces && places.All(place => IsAlive(_eventGrounds[place])))
            {
                chosen.AddRange(places);
            }
        }

        if (chosen.Count + 1 < record.LeastPlaces)
        {
            return null;
        }

        return InOneWalk(end, chosen);
    }

    /// <summary><paramref name="places"/> with <paramref name="end"/> as the last: backwards from there, always to the nearest that is left, without long ways back and forth.</summary>
    private List<int> InOneWalk(int end, List<int> places)
    {
        List<int> route = [end];
        List<int> chosen = [.. places.Where(place => place != end)];
        while (chosen.Count > 0)
        {
            Vector3 from = _eventGrounds[route[^1]].Position;
            int nearest = chosen.MinBy(place => SimMath.LengthSquared(_eventGrounds[place].Position - from));
            chosen.Remove(nearest);
            route.Add(nearest);
        }

        route.Reverse();
        return route;
    }

    /// <summary>True when <paramref name="record"/> can be held at <paramref name="ground"/>: at the place of its own, or at any that isn't kept for one event only. Grounds of a match without a Map are for all.</summary>
    private bool IsFor(MapEventRecord record, ReservedPlace ground) =>
        !IsOfPeople(ground) && (Settings.Map == null || (record.Use is DefinitionId use ? ground.Use == use : ground.Use != EventRules!.ClosedRamp?.Use && !EventRules.Catalogue.Any(other => other.Use == ground.Use)));

    /// <summary>False for a place that only made sense for a Side that is out.</summary>
    private bool IsAlive(ReservedPlace ground) => ground.Sharing == PlaceSharing.Everyone || ground.For.All(side => !IsOutOfPlay(side));

    private Vector3 PlaceOf(MapEventRun run) => run.Grounds.Count > 0 ? _eventGrounds[run.Grounds[0]].Position : Vector3.Zero;

    private bool OverlapsEventGround(Vector3 center, float halfX, float halfZ) => _eventGrounds.Exists(ground => ground.Overlaps(center, halfX, halfZ));

    private NavFootprint[] EventGroundFootprints() => [.. _eventGrounds.Select(ground => ground.Footprint)];

    private void WalkMapEvents(IStateWalker walker)
    {
        if (EventRules is not MapEventsRecord rules)
        {
            return;
        }

        if (Settings.Map == null)
        {
            // Those of a Map follow from it; here they were put down one by one.
            WalkList<ReservedPlace>(walker, _eventGrounds, ground =>
            {
                Vector3 position = ground?.Position ?? default;
                float size = ground?.Size.X ?? 0f;
                int set = ground?.Set ?? 0;
                walker.Walk(ref position);
                walker.Walk(ref size);
                walker.Walk(ref set);
                return ground ?? new ReservedPlace(default, set, PlaceSharing.Everyone, [.. _sides], position, new Vector2(size));
            });
        }

        WalkList<DefinitionId>(walker, _playedEvents, played =>
        {
            walker.Walk(ref played);
            return played;
        });
        WalkList<SideId>(walker, _lastEventWinners, winner =>
        {
            int side = (int)winner;
            walker.Walk(ref side);
            return (SideId)side;
        });
        walker.Walk(ref _planEventAt);
        bool isThere = _event != null;
        walker.Walk(ref isThere);
        _event = isThere ? MapEventRun.Walk(walker, _event, rules) : null;
        bool goesOn = _leftOpen != null;
        walker.Walk(ref goesOn);
        _leftOpen = goesOn ? MapEventRun.Walk(walker, _leftOpen, rules) : null;
        WalkClosedRamp(walker);
        bool hasLast = _lastEvent != null;
        walker.Walk(ref hasLast);
        _lastEvent = hasLast ? WalkEventEnd(walker, _lastEvent) : null;
        WalkList<EntityId>(walker, _eventWalkers, each =>
        {
            walker.Walk(ref each);
            return each;
        });
        WalkList<EventPost>(walker, _eventPosts, post => EventPost.Walk(walker, post, _long == null ? _event?.Id ?? default : null));
        walker.Walk(ref _spareClaims);
        walker.Walk(ref _spareClaimPrice);
        WalkList<DeliveryErrand>(walker, _deliveryErrands, errand => DeliveryErrand.Walk(walker, errand));
        WalkEventSales(walker);
        WalkList<FetchErrand>(walker, _fetchErrands, errand => FetchErrand.Walk(walker, errand));
        WalkLongEvents(walker);
        WalkPeoples(walker);
        WalkStory(walker);
    }

    private MapEventEnd WalkEventEnd(IStateWalker walker, MapEventEnd? end)
    {
        DefinitionId played = end?.Event ?? default;
        long closedAt = end?.ClosedAt ?? 0;
        List<MapEventShare> sides = [.. end?.Sides ?? []];
        walker.Walk(ref played);
        walker.Walk(ref closedAt);
        WalkList<MapEventShare>(walker, sides, share =>
        {
            int side = (int)share.Side;
            int score = share.Score;
            int rank = share.Rank;
            long paid = share.Paid.Hundredths;
            int goods = share.Goods;
            int claims = share.Claims;
            int renown = share.Renown;
            walker.Walk(ref side);
            walker.Walk(ref score);
            walker.Walk(ref rank);
            walker.Walk(ref paid);
            walker.Walk(ref goods);
            walker.Walk(ref claims);
            if (_long != null)
            {
                walker.Walk(ref renown);
            }

            return new MapEventShare((SideId)side, score, rank, new Economy.Credits(paid), goods, claims, renown);
        });
        return new MapEventEnd(played, closedAt, [.. sides], Net.ContestViewCodec.Walk(walker, end?.Contest));
    }
}
