using System.Collections.Generic;
using System.Linq;
using NexusClash.Simulation.Buildings;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Economy;
using NexusClash.Simulation.Goods;
using NexusClash.Simulation.Orders;

namespace NexusClash.Simulation.Matches;

/// <summary>
/// The shocks of a world (<see cref="EnvironmentRecord.Shocks"/>) in a mode that has rules for them (<see cref="ShocksRecord"/>). Which one comes and how strong it is, is drawn from <see cref="EventRandom"/>
/// when the first Side could get the forecast, and never before. When it hits, it plays its cards (Match.Cards.cs), and those do the rest. A mode without shocks holds and walks none of this.
/// </summary>
public sealed partial class Match
{
    /// <summary>What covers a building and every card a shock can play, by their ids. It follows from the definitions, so it is no state.</summary>
    private readonly Dictionary<DefinitionId, CardRecord> _shockCards = [];

    private Forecast? _forecast;
    private Forecast? _shock;

    /// <summary>How many shocks have had their time so far, those that weren't to be included.</summary>
    private int _shockRound;

    private ShocksRecord? ShockRules => Environment.Shocks.Count > 0 ? Mode.Economy?.Shocks : null;

    /// <summary>True when shocks can come in this match.</summary>
    internal bool HasShocks => ShockRules != null;

    /// <summary>The shock that is coming, from when the first Side could know of it; null while none is. How strong it is, is a secret, and that there is one at all may be too (<see cref="KnowsForecast"/>).</summary>
    internal Forecast? Forecast => _forecast;

    /// <summary>The shock that is on; null while none is.</summary>
    public Forecast? Shock => _shock;

    /// <summary>True when <paramref name="side"/> has got the forecast: everybody has once it is out, and whoever has a building that shows it earlier gets it before that.</summary>
    internal bool KnowsForecast(SideId side) => _forecast is Forecast forecast && (_tick >= forecast.ToldAt || _tick >= forecast.ToldAt - TicksOf(ForecastSecondsOf(side)));

    /// <summary>True when a Side that the Seat of <paramref name="seat"/> gives Orders for paid to read how strong the coming shock is. The only place that says who may know.</summary>
    internal bool KnowsStrength(SideId seat) => _forecast is Forecast forecast && forecast.Readers.Any(reader => Control.MayOrder(seat, reader));

    /// <summary>How much earlier than everybody <paramref name="side"/> gets a forecast of a shock or a Storm, in seconds: with the best building of its owner and Branches, and the head start its cards give it on all news on top of that.</summary>
    internal int ForecastSecondsOf(SideId side)
    {
        int most = 0;
        foreach (BuildingState building in _buildings)
        {
            if (building.IsAlive && building.IsOperational && building.Side != SideId.Neutral && OwnerOf(building.Side) == OwnerOf(side)
                && Definitions.GetBuilding(building.Definition).ForecastSeconds is > 0 and int seconds && seconds > most && IsManned(building))
            {
                most = seconds;
            }
        }

        return most + HeadStartSecondsOf(side);
    }

    private void OpenShocks()
    {
        if (ShockRules is ShocksRecord rules)
        {
            _shockCards.Add(rules.Cover.Id, rules.Cover);
            foreach (ShockCardRecord each in Environment.Shocks.SelectMany(shock => shock.AllCards()))
            {
                _shockCards.Add(each.Card.Id, each.Card);
            }
        }
    }

    /// <summary>Ends the shock that is over, has the one that is due hit, and thinks of the next when it is time.</summary>
    private void TickShocks()
    {
        if (ShockRules is not ShocksRecord rules)
        {
            return;
        }

        if (_shock is Forecast over && _tick >= over.EndsAt)
        {
            _shock = null;
        }

        if (_forecast is Forecast due && _tick >= due.HitsAt)
        {
            _forecast = null;
            _shock = due;
            Hit(due);
        }

        if (_forecast == null && _tick >= rules.Times.AnnouncedAt(_shockRound) - TicksOf(Definitions.EarliestForecastSeconds) - LongestHeadStart())
        {
            _forecast = DrawForecast(rules, _shockRound);
            _shockRound++;
        }

        if (_forecast is Forecast told && _tick == told.ToldAt)
        {
            _ticker!.Add(new ShockAnnounced(_tick, told.Shock));
            foreach (SideId reader in told.Readers)
            {
                _ticker.Add(new ForecastRead(_tick, reader, told.Shock));
            }
        }
    }

    private void Hit(Forecast due)
    {
        foreach (ShockCardRecord each in Environment.Shocks.First(shock => shock.Id == due.Shock).CardsOf(due.IsHard))
        {
            if (each.Goods.Count == 0)
            {
                PutInPlay(each.Card, default);
            }

            foreach (DefinitionId good in each.Goods)
            {
                PutInPlay(each.Card, new CardTarget(Good: good));
            }
        }
    }

    /// <summary>
    /// The shock numbered <paramref name="round"/>; null when none can come then. One would still be felt too shortly before the Closing Bell, or every shock of the world names a Good that isn't traded or that
    /// nobody here can make.
    /// </summary>
    private Forecast? DrawForecast(ShocksRecord rules, int round)
    {
        long hitsAt = rules.Times.ComesAt(round);
        DefinitionId[] made = [.. MakeableBySide().SelectMany(side => side).Distinct().Where(_market!.Trades)];
        ShockRecord[] fitting =
        [
            .. Environment.Shocks.Where(shock => shock.GoodsNamed().All(made.Contains)
                && (Mode.Economy!.Buyouts is not BuyoutRecord buyouts
                    || hitsAt + TicksOf(shock.AllCards().Max(each => each.Card.NoticeSeconds + each.Card.Seconds + each.Card.AfterSeconds) + rules.ClearBeforeBellSeconds) <= TicksOf(buyouts.ClosingBellSeconds))),
        ];
        return fitting.Length == 0 ? null
            : new Forecast(EventRandom.Pick(fitting).Id, EventRandom.Next(0, 1000) < rules.HardPerMille, rules.Times.AnnouncedAt(round), hitsAt, rules.Times.GoesAt(round), []);
    }

    private OrderOutcome SubmitShockOrder(SideId issuer, MatchOrder order, OrderTag tag) => OrderOutcome.Of(tag, order.Kind,
        ShockRules is not ShocksRecord rules ? OrderRejection.InvalidOrder
        : order.Kind == MatchOrderKind.ReadForecast ? ReadForecast(rules, issuer)
        : CoverBuilding(rules, issuer, order));

    private OrderRejection ReadForecast(ShocksRecord rules, SideId side)
    {
        if (!KnowsForecast(side))
        {
            return OrderRejection.NoForecast;
        }

        Forecast forecast = _forecast!;
        if (forecast.Readers.Contains(side))
        {
            return OrderRejection.AlreadyRead;
        }

        OrderRejection rejection = Pay(side, Credits.Of(rules.ReadCredits));
        if (rejection != OrderRejection.None)
        {
            return rejection;
        }

        _forecast = forecast with { Readers = [.. forecast.Readers, side] };
        if (_tick > forecast.ToldAt)
        {
            // Before that it would tell everybody of a forecast they haven't got: it is written with the forecast then.
            _ticker!.Add(new ForecastRead(_tick, side, forecast.Shock));
        }

        return OrderRejection.None;
    }

    /// <summary>Covers a building for the shock <paramref name="order"/>'s Side has the forecast of, or else for the one that is on. It costs what the Order names of the prices there are.</summary>
    private OrderRejection CoverBuilding(ShocksRecord rules, SideId side, MatchOrder order)
    {
        OrderRejection rejection = ValidateOwnBuilding(side, order.Target, out BuildingState? building);
        if (rejection != OrderRejection.None || building == null)
        {
            return rejection;
        }

        if (!building.IsOperational)
        {
            return OrderRejection.NotOperational;
        }

        if ((KnowsForecast(side) ? _forecast : _shock) is not Forecast shock)
        {
            return OrderRejection.NoForecast;
        }

        // Whether it is hit when the shock is mild, hard or both is not said: that would tell how strong it is.
        if (SourceOf(building) is not DefinitionId good || Environment.Shocks.First(each => each.Id == shock.Shock) is not ShockRecord coming
            || !(coming.MaySlow(good) || (coming.MayBurnMore && building.AutomaticFactory != null)))
        {
            return OrderRejection.NothingToAffect;
        }

        CardInPlay? before = CardOn<WorkThroughShocks>(building);
        if (before != null && before.EndsAt >= shock.EndsAt)
        {
            return OrderRejection.AlreadySet;
        }

        GoodAmount price = rules.CoverPrices.FirstOrDefault(each => each.Good == order.Definition);
        if (price.Amount == 0)
        {
            return OrderRejection.InvalidOrder;
        }

        if (!Goods.TryCharge(side, new GoodsContext(building.Id, building.Position), [price]))
        {
            return OrderRejection.NotEnoughGoods;
        }

        if (before != null)
        {
            EndCard(before.Id);
        }

        PutInPlay(rules.Cover, new CardTarget(building.Id), shock.EndsAt);
        return OrderRejection.None;
    }

    /// <summary>The Good <paramref name="building"/> gathers or its recipe is for; null when it does neither.</summary>
    private DefinitionId? SourceOf(BuildingState building) => Definitions.GetBuilding(building.Definition).StationGood ?? ActiveRecipeOf(building)?.MainGood;

    /// <summary>How fast <paramref name="building"/> works in what goes on in the whole world now, as a share of its own speed.</summary>
    private float WorldFactorOf(BuildingState building)
    {
        float factor = 1f;
        foreach (CardInPlay card in _cards)
        {
            if (card.Target == default && card.WorksAt(_tick) && CardRecordOf(card.Card).EffectOf<SlowSources>() is SlowSources slowed && SourceOf(building) is DefinitionId good && slowed.Goods.Contains(good))
            {
                factor *= slowed.PerMille / 1000f;
            }
        }

        return factor < 1f && CardOn<WorkThroughShocks>(building) != null ? 1f : factor;
    }

    private void WalkShocks(IStateWalker walker)
    {
        if (ShockRules == null)
        {
            return;
        }

        walker.Walk(ref _shockRound);
        _forecast = WalkForecast(walker, _forecast);
        _shock = WalkForecast(walker, _shock);
    }

    private static Forecast? WalkForecast(IStateWalker walker, Forecast? forecast)
    {
        bool isThere = forecast != null;
        walker.Walk(ref isThere);
        return isThere ? Forecast.Walk(walker, walker.IsReading ? null : forecast) : null;
    }
}
