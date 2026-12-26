using System.Collections.Generic;
using System.Linq;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Economy;
using NexusClash.Simulation.Goods;
using NexusClash.Simulation.Matches;
using NexusClash.Simulation.Orders;
using NexusClash.Simulation.Views;

namespace NexusClash.Simulation.Bot.Business;

/// <summary>
/// Gets a Bot ready for a shock: it pays to read how strong it will be when enough hangs on that, covers what would stand still, and buys what will be dearer and sells what will be cheaper shortly before. Until it has read
/// the forecast it reckons with both strengths, as likely as the rules say.
/// </summary>
internal sealed class ShockDirector
{
    private readonly Stash _stash;
    private readonly Delays<long> _reads;
    private readonly Delays<(EntityId Building, long Hits)> _covers;
    private readonly HashSet<(int Good, long Hits)> _traded = [];

    public ShockDirector(MatchRandom random, Stash stash)
    {
        _stash = stash;
        _reads = new Delays<long>(random);
        _covers = new Delays<(EntityId, long)>(random);
    }

    public void Tick(IDesk desk)
    {
        if (desk.Economy.Shocks is not ShocksRecord rules || desk.View.Shocks is not ShocksView shocks)
        {
            return;
        }

        if (shocks.Forecast is ForecastView forecast && Find(desk, forecast.Shock) is ShockRecord coming)
        {
            // The same number for the same shock each time it looks.
            long hits = desk.View.Tick + (long)SimMath.Round(forecast.HitsInSeconds * TickRate.TicksPerSecond);
            double hard = HardnessOf(rules, forecast.IsHard);
            if (forecast.IsHard == null && !desk.View.Controlled.Any(side => forecast.Readers.Contains(side)))
            {
                Read(desk, rules, coming, hits);
            }

            Cover(desk, rules, coming, hard, rules.Times.StaySeconds, hits);
            if (forecast.HitsInSeconds <= desk.Rules.ShockTradeSeconds)
            {
                Trade(desk, rules, coming, hard, forecast.HitsInSeconds, hits);
            }
        }
        else if (shocks.Current is ShockView current && Find(desk, current.Shock) is ShockRecord on)
        {
            Cover(desk, rules, on, current.IsHard ? 1d : 0d, current.SecondsLeft, -1);
        }
    }

    /// <summary>How likely the coming shock closes one of the Bot's buildings, as far as it knows.</summary>
    public static double ClosesSomething(IDesk desk)
    {
        if (desk.Economy.Shocks is not ShocksRecord rules || desk.View.Shocks?.Forecast is not ForecastView forecast || Find(desk, forecast.Shock) is not ShockRecord shock)
        {
            return 0d;
        }

        double hard = HardnessOf(rules, forecast.IsHard);
        double most = 0d;
        foreach (BuildingView building in desk.View.Buildings)
        {
            if (desk.View.Controlled.Contains(building.Side) && ShockSources.GoodOf(building, desk.Definitions) is DefinitionId good && !Sight.IsCovered(desk, building.Id))
            {
                most = SimMath.Max(most, (SpeedIn(shock.Hard, good) <= 0d ? hard : 0d) + (SpeedIn(shock.Mild, good) <= 0d ? 1d - hard : 0d));
            }
        }

        return most;
    }

    private static double HardnessOf(ShocksRecord rules, bool? isHard) => isHard is bool known ? (known ? 1d : 0d) : rules.HardPerMille / 1000d;

    private static ShockRecord? Find(IDesk desk, DefinitionId id)
    {
        foreach (ShockRecord shock in desk.Shocks)
        {
            if (shock.Id == id)
            {
                return shock;
            }
        }

        return null;
    }

    /// <summary>How fast a source of <paramref name="good"/> works under <paramref name="cards"/>, as a share of its usual speed.</summary>
    private static double SpeedIn(ValueList<ShockCardRecord> cards, DefinitionId good)
    {
        double speed = 1d;
        foreach (ShockCardRecord card in cards)
        {
            speed *= card.Card.EffectOf<SlowSources>() is SlowSources slow && slow.Goods.Contains(good) ? slow.PerMille / 1000d : 1d;
        }

        return speed;
    }

    /// <summary>What <paramref name="good"/> costs under <paramref name="cards"/>, as a share of what it does before.</summary>
    private static double PriceIn(ValueList<ShockCardRecord> cards, DefinitionId good)
    {
        double price = 1d;
        foreach (ShockCardRecord card in cards)
        {
            price *= card.Goods.Contains(good) && card.Card.EffectOf<MovePrice>() is MovePrice move ? move.PerMille / 1000d : 1d;
        }

        return price;
    }

    /// <summary>Pays for the forecast when what the Bot does differs enough between a mild and a hard shock.</summary>
    private void Read(IDesk desk, ShocksRecord rules, ShockRecord shock, long hits)
    {
        double atStake = 0d;
        foreach (BuildingView building in desk.View.Buildings)
        {
            if (desk.View.Controlled.Contains(building.Side) && ShockSources.GoodOf(building, desk.Definitions) is DefinitionId good)
            {
                atStake += desk.EarningsAt(building.Id) * SimMath.Abs(SpeedIn(shock.Hard, good) - SpeedIn(shock.Mild, good)) * rules.Times.StaySeconds / 60d;
            }
        }

        for (int good = 0; good < desk.GoodCount; good++)
        {
            DefinitionId id = desk.GoodAt(good).Id;
            double differs = SimMath.Abs(PriceIn(shock.Hard, id) - PriceIn(shock.Mild, id));
            atStake += differs > 0d ? differs * (desk.SaleOf(good, desk.SpareOf(good)) + desk.CostOf(good, Stash.LotOf(desk, good, desk.Character.ShockCredits))) : 0d;
        }

        if (atStake >= rules.ReadCredits * (double)desk.Rules.ReadForecastTimes && rules.ReadCredits <= desk.QuickPurse
            && _reads.IsDue(hits, desk.Seconds, desk.Rules.AnswerLeastSeconds, desk.Rules.AnswerMostSeconds))
        {
            desk.Does(MatchOrder.ReadForecast(desk.Seat));
        }
    }

    private void Cover(IDesk desk, ShocksRecord rules, ShockRecord shock, double hard, double seconds, long hits)
    {
        foreach (BuildingView building in desk.View.Buildings)
        {
            if (!desk.View.Controlled.Contains(building.Side) || building.Bigger?.IsClosed == true || building.IsDeconstructing == true || !ShockSources.MayHit(shock, building, desk.Definitions) || Sight.IsCovered(desk, building.Id)
                || ShockSources.GoodOf(building, desk.Definitions) is not DefinitionId good)
            {
                continue;
            }

            double lost = desk.EarningsAt(building.Id) * ((hard * (1d - SpeedIn(shock.Hard, good))) + ((1d - hard) * (1d - SpeedIn(shock.Mild, good)))) * seconds / 60d;
            GoodAmount? cheapest = null;
            double least = double.PositiveInfinity;
            foreach (GoodAmount price in rules.CoverPrices)
            {
                if (desk.IndexOf(price.Good) is >= 0 and int index)
                {
                    int missing = SimMath.Max(0, price.Amount - desk.StockOf(building.Side, index));
                    double cost = desk.CostOf(index, missing) + desk.SaleOf(index, price.Amount - missing);
                    (cheapest, least) = cost < least ? (price, cost) : (cheapest, least);
                }
            }

            if (cheapest is not GoodAmount chosen || lost < least * desk.Rules.CoverGainPerMille / 1000d || least > desk.QuickPurse
                || !_covers.IsDue((building.Id, hits), desk.Seconds, desk.Rules.AnswerLeastSeconds, desk.Rules.AnswerMostSeconds))
            {
                continue;
            }

            int lacks = chosen.Amount - desk.StockOf(building.Side, desk.IndexOf(chosen.Good));
            if (lacks <= 0 || desk.Does(MatchOrder.BuyGood(building.Side, chosen.Good, lacks)))
            {
                desk.Does(MatchOrder.CoverBuilding(building.Side, building.Id, chosen.Good));
            }
        }
    }

    /// <summary>Buys a lot of what will be dearer and sells what it can spare of what will be cheaper, each once for a shock.</summary>
    private void Trade(IDesk desk, ShocksRecord rules, ShockRecord shock, double hard, double seconds, long hits)
    {
        double kept = 1d - (desk.Economy.SaleFeePerMille / 1000d);
        for (int good = 0; good < desk.GoodCount; good++)
        {
            DefinitionId id = desk.GoodAt(good).Id;
            double price = (hard * PriceIn(shock.Hard, id)) + ((1d - hard) * PriceIn(shock.Mild, id));
            if (price == 1d || !_traded.Add((good, hits)))
            {
                continue;
            }

            if (price * kept > 1d)
            {
                _stash.Buy(desk, good, from: desk.Seconds + seconds, until: desk.Seconds + seconds + rules.Times.StaySeconds - (2d * desk.Rules.LookSeconds));
            }
            else if (price < 1d && desk.SpareOf(good) is > 0 and int spare)
            {
                desk.Does(MatchOrder.SellGood(desk.Seat, id, spare));
            }
        }
    }
}
