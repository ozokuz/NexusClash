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
using NexusClash.Simulation.Units;

namespace NexusClash.Simulation.Matches;

/// <summary>
/// Traders of a mode that has them (<see cref="TradersRecord"/>). The landings follow from the finished Map. Who comes, where and with what is
/// drawn from <see cref="EventRandom"/> in the tick it is announced. Once the skyship is down it takes one bill after another, in the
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

    /// <summary>The Trader announced or landed; null while there is none.</summary>
    public TraderVisit? Trader => _trader;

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
    private void ChooseLandings(GeneratedMap map)
    {
        if (TraderRules is not TradersRecord rules)
        {
            return;
        }

        NavFootprint[] blocked = [.. AllSolids(), .. map.Obstacles.Select(obstacle => new NavFootprint(obstacle.GroundCenter, new Vector2(obstacle.Size.X, obstacle.Size.Z)))];
        NavFootprint[][] homes = [.. _buildings.Where(IsHq).GroupBy(hq => MatchFormats.TeamOf(Settings.Format, hq.Side)).Select(team => team.Select(hq => hq.NavFootprint).ToArray())];
        Vector2 footprint = new(rules.Landings.Cells * BuildGrid.CellSize);
        foreach (Vector3 spot in EventGrounds.Choose(
            rules.Landings, new WalkingGround(GroundCorners, blocked), BuildGrid, map.Terrain, Settings.RampBuildClearance, homes, blocked))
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

        if (_trader == null && _tick >= rules.Times.AnnouncedAt(_traderRound))
        {
            _trader = DrawTrader(rules, _traderRound);
            _traderRound++;
        }

        if (!HasTraderLanded || _tick < _nextBillAt)
        {
            return;
        }

        // One that has nothing to trade is turned away at once and costs the others no time.
        while (_trader is { Left: > 0 } visit && NextInLineAt(visit.Id) is UnitState runner)
        {
            bool traded = TakeBill(visit, runner.Side, rules.GoodsPerBill * RaceWeightOf(runner));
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
        SideBooks books = BooksOf(side)!;
        int stock = Goods.Available(side, GoodsContext.SideWide, visit.Good);
        int amount = SimMath.Min(most, visit.Left);
        if (visit.Wants)
        {
            amount = SimMath.Min(amount, stock);
        }
        else
        {
            amount = SimMath.Min(amount, RoomOf(side) - stock);
            while (amount > 0 && new Credits(visit.Each.Hundredths * amount) > books.Credits)
            {
                amount--;
            }
        }

        if (amount <= 0)
        {
            return false;
        }

        Credits money = new(visit.Each.Hundredths * amount);
        if (visit.Wants)
        {
            Goods.TryCharge(side, GoodsContext.SideWide, visit.Good, amount);
            books.Receive(money);
        }
        else
        {
            books.TryPay(money);
            Goods.Deposit(side, GoodsContext.SideWide, visit.Good, amount);
        }

        _trader = visit with { Left = visit.Left - amount };
        return true;
    }

    private TraderVisit? DrawTrader(TradersRecord rules, int round)
    {
        int landing = EventRandom.Next(0, _landings.Count);
        DefinitionId[] wanted = GoodsForDeals();
        DefinitionId[] brought = GoodsFromAfar();
        bool wants = EventRandom.Next(0, 1000) < rules.WantsPerMille;
        wants = brought.Length == 0 || (wants && wanted.Length > 0);
        DefinitionId[] goods = wants ? wanted : brought;
        if (goods.Length == 0)
        {
            return null;
        }

        GoodRecord good = Definitions.GetGood(EventRandom.Pick(goods));
        long normal = Credits.Of(good.Price).Hundredths;
        long now = _market!.PriceOf(good.Id).Hundredths;
        long price = wants
            ? (now > normal ? now : normal) * EventRandom.Next(rules.LeastPaidPerMille, rules.MostPaidPerMille + 1) / 1000
            : (now < normal ? now : normal) * EventRandom.Next(rules.LeastAskedPerMille, rules.MostAskedPerMille + 1) / 1000;
        int amount = AmountWorth(good, EventRandom.Next(rules.LeastWorth, rules.MostWorth + 1));
        if (!wants)
        {
            _broughtGood = good.Id;
        }

        TraderVisit visit = new(
            AllocateId(), landing, wants, good.Id, amount, new Credits(price < 1 ? 1 : price), rules.Times.ComesAt(round), rules.Times.GoesAt(round));
        _ticker!.Add(new TraderAnnounced(_tick, good.Id, amount, wants));
        return visit;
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
