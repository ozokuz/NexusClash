using System.Collections.Generic;
using System.Numerics;
using NexusClash.Simulation.Buildings;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Events;
using NexusClash.Simulation.Goods;
using NexusClash.Simulation.Peoples;
using NexusClash.Simulation.Units;

namespace NexusClash.Simulation.Matches;

/// <summary>
/// Map events where Goods lie somewhere: what a Worker brings comes out of a building of its Side, what is given lies on the ground at the event until somebody fetches it, and Renown is kept for each Side.
/// </summary>
public sealed partial class Match
{
    /// <summary>The event or people whose rules run right now: what it asks of the match is about its own places and people. Null between those.</summary>
    private EventSite? _hosted;

    /// <summary>The Renown <paramref name="side"/> has by Map events, which may be below 0; 0 in a match without open country.</summary>
    public int RenownOf(SideId side) => _long?.Renown[(int)side] ?? 0;

    /// <summary>What <paramref name="ask"/> says while the match answers for <paramref name="run"/>.</summary>
    private T Hosted<T>(EventSite run, System.Func<T> ask)
    {
        EventSite? before = _hosted;
        _hosted = run;
        T answer = ask();
        _hosted = before;
        return answer;
    }

    private void Hosted(EventSite run, System.Action act) => Hosted(run, () =>
    {
        act();
        return true;
    });

    int IEventHost.TimesUnanswered => _long?.Unanswered.GetValueOrDefault(_hosted!.Event) ?? 0;

    void IEventHost.GiveRenown(SideId side, int renown)
    {
        if (_long != null)
        {
            AddRenown(side, renown);
            NoteGain(side, renown: renown);
        }
    }

    void IEventHost.LayBeforeHq(GoodAmounts goods, Vector3 hq) => ((IEventHost)this).Lay(goods, ((IEventHost)this).OpenPlaceNear(hq + new Vector3(0f, 0f, BeforeHq)));

    void IEventHost.Lay(GoodAmounts goods, Vector3 at)
    {
        int laid = 0;
        foreach (GoodAmount each in goods)
        {
            float away = CrateSpacing * SimMath.Sqrt(laid);
            Vector3 spot = at + new Vector3(away * (float)SimMath.Cos(laid * CrateTurn), 0f, away * (float)SimMath.Sin(laid * CrateTurn));
            DropPile(each.Good, spot with { Y = GroundHeightAt(spot) }, each.Amount, EventRules!.Open!.PrizeSeconds);
            laid++;
        }
    }

    Vector3 IEventHost.OpenPlaceNear(Vector3 from) => TrySampleNavMesh(from, WalkerSampleDistance, out Vector3 place) ? place : from;

    /// <summary>Whether <paramref name="record"/> can be drawn: one that wasn't played yet, or that nobody came to and that comes again once some others were.</summary>
    private bool MayCome(MapEventRecord record)
    {
        if (_long == null)
        {
            return !_playedEvents.Contains(record.Id);
        }

        return !(record.StaysOpen && _leftOpen != null) && (!_playedEvents.Contains(record.Id) || IsBack(record));
    }

    private bool IsBack(MapEventRecord record) => _long?.Unanswered.GetValueOrDefault(record.Id) is > 0 and int times && times <= record.Returns && _playedEvents.Count - _playedEvents.LastIndexOf(record.Id) > EventRules!.Open!.EventsBetweenReturns;

    /// <summary>Counts the Close of <paramref name="record"/> when nobody was there. Once somebody was it doesn't come again.</summary>
    private void NoteAnswer(MapEventRecord record, bool isAnswered)
    {
        if (isAnswered)
        {
            _long?.Unanswered.Remove(record.Id);
        }
        else if (_long != null)
        {
            _long.Unanswered[record.Id] = _long.Unanswered.GetValueOrDefault(record.Id) + 1;
        }
    }

    /// <summary>Everything that Map events of open country do in a tick beside the contest that is on.</summary>
    private void TickEventCountry()
    {
        if (_long is LongEventState state)
        {
            TickEventCarts(state);
            TickRings(state);
            state.Tidy(_tick);
        }
    }

    /// <summary>The most <paramref name="unit"/> carries at once to a contest that lets it bring <paramref name="perTrip"/>: where Goods lie somewhere it has only its two hands.</summary>
    private int EventLoadOf(int perTrip) => _stores is LocalStores stores ? SimMath.Min(perTrip, stores.Rules.HandLoad) : perTrip;

    /// <summary>True when <paramref name="side"/> has a load of <paramref name="good"/> somewhere that a Worker could take.</summary>
    private bool HasForEvent(SideId side, DefinitionId good, int least) => _stores == null ? Goods.Available(side, GoodsContext.SideWide, good) >= least : SourceWith(side, new GoodAmount(good, least), default) != null;

    private int AvailableAt(SideId side, BuildingState source, DefinitionId good) => Goods.Available(side, _stores == null ? GoodsContext.SideWide : AtBuilding(source), good);

    /// <summary>Takes a load out of <paramref name="source"/> into somebody's hands, or out of the Stockpile.</summary>
    private bool TryLoadForEvent(SideId side, BuildingState source, DefinitionId good, int amount) =>
        _stores == null ? Goods.TryCharge(side, GoodsContext.SideWide, good, amount) : TryTakeInHand(side, AtBuilding(source), new GoodAmount(good, amount));

    /// <summary>What a Worker has in its hands, which it brings to a Map event or home from one.</summary>
    private IEnumerable<GoodAmount> GoodsForEvents()
    {
        foreach (DeliveryErrand errand in _deliveryErrands)
        {
            if (errand.Load > 0)
            {
                yield return new GoodAmount(errand.Good, errand.Load);
            }
        }

        foreach (EnvoyErrand errand in _envoyErrands)
        {
            if (errand.HasGift)
            {
                yield return new GoodAmount(errand.Good, errand.Amount);
            }
        }

        foreach (FetchErrand errand in _fetchErrands)
        {
            if (errand.Load is GoodAmount load)
            {
                yield return load;
            }
        }

        foreach (PeopleState people in _peoples)
        {
            foreach (Lighter lighter in people.Lighters)
            {
                if (lighter.Load is GoodAmount load)
                {
                    yield return load;
                }
            }
        }
    }
}
