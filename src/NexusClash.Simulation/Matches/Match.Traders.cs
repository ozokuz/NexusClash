using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using NexusClash.Simulation.Buildings;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Economy;
using NexusClash.Simulation.Events;
using NexusClash.Simulation.Goods;
using NexusClash.Simulation.MapGeneration;
using NexusClash.Simulation.Navigation;
using NexusClash.Simulation.Orders;
using NexusClash.Simulation.Units;

namespace NexusClash.Simulation.Matches;

/// <summary>
/// Traders of a mode that has them (<see cref="TradersRecord"/>). The landings follow from the finished Map. Who comes, where and with what is
/// drawn from <see cref="EventRandom"/> in the tick it is announced, or earlier when a Side has a head start (Match.HeadStarts.cs). Once the skyship is down it takes one bill after another, in the
/// order the Workers came; each bill moves Goods and Credits between the Trader and the Worker's Side, whatever the Worker carries.
/// </summary>
public sealed partial class Match
{
    private readonly List<Landing> _landings = new();
    private TraderVisit? _trader;

    /// <summary>How many Traders were announced so far.</summary>
    private int _traderRound;

    /// <summary>The first tick in which the Trader can take another bill.</summary>
    private long _nextBillAt;

    /// <summary>What the last Trader brought that brought anything: a contract may ask for it too.</summary>
    private DefinitionId? _broughtGood;

    private TradersRecord? TraderRules => Mode.Economy?.Traders;

    /// <summary>Where Traders can land. Empty in a mode without them and on a Map with no fair place, where none ever come.</summary>
    public IReadOnlyList<Landing> Landings => _landings;

    /// <summary>The Trader announced to everybody or landed; null while there is none.</summary>
    public TraderVisit? Trader => _trader is TraderVisit visit && _tick >= PublicAt(visit) ? visit : null;

    /// <summary>The same for <paramref name="side"/>, which may hear of it earlier.</summary>
    public TraderVisit? TraderKnownTo(SideId side) => _trader is TraderVisit visit && HasHeardOf(side, PublicAt(visit)) ? visit : null;

    /// <summary>The same for the Seat of <paramref name="seat"/>, null for a Spectator.</summary>
    internal TraderVisit? TraderKnownToSeat(SideId? seat) => _trader is TraderVisit visit && SeatHasHeardOf(seat, PublicAt(visit)) ? visit : null;

    /// <summary>The tick in which everybody is told of <paramref name="visit"/>.</summary>
    private long PublicAt(TraderVisit visit) => visit.LandsAt - TicksOf(TraderRules!.Times.NoticeSeconds);

    /// <summary>True while the Trader is there to trade with.</summary>
    public bool HasTraderLanded => _trader is TraderVisit visit && _tick >= visit.LandsAt;

    /// <summary>Adds a landing at the cells nearest <paramref name="position"/>, for a match without a Map.</summary>
    public void AddLanding(Vector3 position)
    {
        TradersRecord rules = TraderRules ?? throw new InvalidOperationException("The Match mode has no Traders.");
        Vector2 footprint = new(rules.Landings.Cells * BuildGrid.CellSize);
        _landings.Add(new Landing(BuildGrid.SnapFootprint(position, footprint), footprint));
    }

    /// <summary>Chooses the landings on <paramref name="map"/>, once everything else stands there.</summary>
    /// <param name="isAnew">True when what closed a way made room since. They are then as fair while nothing stands on the places kept free as once something does.</param>
    private void ChooseLandings(GeneratedMap map, bool isAnew = false)
    {
        _landings.Clear();
        if (TraderRules is not TradersRecord rules)
        {
            return;
        }

        NavFootprint[] solids = [.. AllSolids(), .. map.Obstacles.Select(obstacle => new NavFootprint(obstacle.GroundCenter, new Vector2(obstacle.Size.X, obstacle.Size.Z)))];
        NavFootprint[] blocked = [.. solids, .. EventGroundFootprints(), .. GladeGrounds()];
        NavFootprint[][] homes = [.. _buildings.Where(IsHq).GroupBy(hq => MatchFormats.TeamOf(Settings.Format, hq.Side)).Select(team => team.Select(hq => hq.NavFootprint).ToArray())];
        Vector2 footprint = new(rules.Landings.Cells * BuildGrid.CellSize);
        Vector3? kept = EventRules?.LandingRoom is PlaceSetRules room ? map.Reserved.FirstOrDefault(place => place.Use == room.Use)?.Position : null;
        foreach (Vector3 spot in EventGrounds.Choose(
            rules.Landings, new WalkingGround(GroundCorners, blocked), BuildGrid, map.Terrain, Settings.RampBuildClearance, homes, blocked, kept, isAnew ? new WalkingGround(GroundCorners, solids) : null))
        {
            _landings.Add(new Landing(spot, footprint));
        }
    }

    private RacePlace? TraderPlaceOf(EntityId place) => _trader is TraderVisit visit && visit.Id == place
        ? new RacePlace(_landings[visit.Landing].Ground, TraderRules!.QueueReach)
        : null;

    /// <summary>Lets a Trader that is done leave, announces the next one when it is time, and has the one that is there take its next bill.</summary>
    private void TickTraders()
    {
        if (TraderRules is not TradersRecord rules || _landings.Count == 0)
        {
            return;
        }

        if (_trader is TraderVisit gone && (gone.Left <= 0 || _tick >= gone.LeavesAt))
        {
            _trader = null;
            EndRace(gone.Id);
        }

        bool isNew = _trader == null && _tick >= rules.Times.AnnouncedAt(_traderRound) - LongestHeadStart();
        if (isNew)
        {
            _trader = DrawTrader(rules, _traderRound);
            _traderRound++;
        }

        // One drawn for a head start waits for the tick in which everybody hears of it.
        if (_trader is TraderVisit coming && (isNew ? _tick >= PublicAt(coming) : _tick == PublicAt(coming)))
        {
            _broughtGood = coming.Wants ? _broughtGood : coming.Good;
            _ticker!.Add(new TraderAnnounced(_tick, coming.Good, coming.Left, coming.Wants));
        }

        if (!HasTraderLanded || _tick < _nextBillAt)
        {
            return;
        }

        // One that has nothing to trade is turned away at once and costs the others no time.
        while (_trader is { Left: > 0 } visit && NextInLineAt(visit.Id) is UnitState runner)
        {
            bool traded = TakeBill(visit, runner.Side, BillOf(runner, rules));
            LeaveRace(runner.Id);
            if (runner.Queue.Count == 0)
            {
                SendHome(runner);
            }

            if (traded)
            {
                _nextBillAt = _tick + SimMath.Max(1, (int)(rules.BillSeconds * TickRate.TicksPerSecond));
                return;
            }
        }
    }

    /// <summary>Trades up to <paramref name="most"/> with <paramref name="side"/>: as many as it has, or can pay and hold. False when that is none.</summary>
    private bool TakeBill(TraderVisit visit, SideId side, int most)
    {
        int stock = Goods.Available(side, GoodsContext.SideWide, visit.Good);
        int amount = SimMath.Min(most, visit.Left);
        if (visit.Wants)
        {
            amount = SimMath.Min(amount, stock);
        }
        else
        {
            amount = SimMath.Min(amount, RoomOf(side) - stock);
            while (amount > 0 && Pay(side, visit.Each * amount) != OrderRejection.None)
            {
                amount--;
            }
        }

        if (amount <= 0)
        {
            return false;
        }

        if (visit.Wants)
        {
            Goods.TryCharge(side, GoodsContext.SideWide, visit.Good, amount);
            BooksOf(side)!.ReceiveForGoods(visit.Each * amount);
        }
        else
        {
            NoteBought(side, visit.Good, amount, visit.Each * amount);
            Goods.Deposit(side, GoodsContext.SideWide, visit.Good, amount);
        }

        _trader = visit with { Left = visit.Left - amount };
        return true;
    }

    private TraderVisit? DrawTrader(TradersRecord rules, int round)
    {
        int landing = EventRandom.Next(0, _landings.Count);
        DefinitionId[] wanted = InReach(GoodsForDeals(), rules.LeastWorth, rules.MostWorth);
        DefinitionId[] brought = InReach(GoodsFromAfar(), rules.LeastWorth, rules.MostWorth);
        bool wants = EventRandom.Next(0, 1000) < rules.WantsPerMille;
        wants = brought.Length == 0 || (wants && wanted.Length > 0);
        DefinitionId[] goods = wants ? wanted : brought;
        if (goods.Length == 0)
        {
            return null;
        }

        GoodRecord good = Definitions.GetGood(EventRandom.Pick(goods));
        var normal = Credits.Of(good.Price);
        Credits now = _market!.PriceOf(good.Id);
        Credits each = wants
            ? OfferedPrice(now > normal ? now : normal, EventRandom.Next(rules.LeastPaidPerMille, rules.MostPaidPerMille + 1))
            : OfferedPrice(now < normal ? now : normal, EventRandom.Next(rules.LeastAskedPerMille, rules.MostAskedPerMille + 1));
        int amount = DrawAmount(good, rules.LeastWorth, rules.MostWorth);
        return new TraderVisit(AllocateId(), landing, wants, good.Id, amount, each, rules.Times.ComesAt(round), rules.Times.GoesAt(round));
    }

    /// <summary>The Goods on the Market that no Side can make on this Map, in the Market's order; all others when there are none.</summary>
    private DefinitionId[] GoodsFromAfar()
    {
        List<HashSet<DefinitionId>> made = MakeableBySide();
        DefinitionId[] afar = [.. _market!.Goods.Select(good => good.Id).Where(good => !made.Exists(side => side.Contains(good)))];
        return afar.Length > 0 ? afar : [.. _market.Goods.Select(good => good.Id)];
    }

    private void WalkTraders(IStateWalker walker)
    {
        if (TraderRules == null)
        {
            return;
        }

        WalkList<Landing>(walker, _landings, landing => Landing.Walk(walker, landing));
        walker.Walk(ref _traderRound);
        walker.Walk(ref _nextBillAt);
        walker.Walk(ref _broughtGood);
        bool isThere = _trader != null;
        walker.Walk(ref isThere);
        if (isThere)
        {
            _trader = TraderVisit.Walk(walker, walker.IsReading ? null : _trader);
        }
        else
        {
            _trader = null;
        }

        WalkRaces(walker);
    }
}
