using System.Linq;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Matches;

namespace NexusClash.Simulation.Economy;

/// <summary>Keep <paramref name="Keep"/> of a Good and sell the rest while its price is above <paramref name="Above"/>.</summary>
public sealed record SellLine(int Keep, Credits Above);

/// <summary>Buy a Good until there are <paramref name="UpTo"/> of it, while its price is below <paramref name="Below"/>.</summary>
public sealed record BuyLine(int UpTo, Credits Below);

/// <summary>The automatic lines a Side has on one Good; null for each it hasn't set.</summary>
public sealed record GoodLines(DefinitionId Good, SellLine? Sell, BuyLine? Buy)
{
    /// <summary>
    /// How many pieces the sell line sells now, up to <paramref name="most"/>, by a Side with <paramref name="stock"/> of them. It stops before
    /// a piece that the Side's own buy line would buy straight back.
    /// </summary>
    internal int PiecesToSell(GoodRecord good, int shelf, int stock, int most)
    {
        int pieces = 0;
        while (Sell is SellLine sell && pieces < most && stock - pieces > sell.Keep && MarketPrices.PriceAt(good, shelf + pieces) > sell.Above
            && !(Buy is BuyLine buy && stock - pieces - 1 < buy.UpTo && MarketPrices.PriceAt(good, shelf + pieces + 1) < buy.Below))
        {
            pieces++;
        }

        return pieces;
    }

    /// <summary>
    /// How many pieces the buy line buys now, up to <paramref name="most"/> and the <paramref name="onSale"/> there are, for a Side with <paramref name="stock"/> of them, room for
    /// <paramref name="room"/> and <paramref name="credits"/> to spend. It stops before a piece that the Side's own sell line would sell straight back.
    /// </summary>
    internal int PiecesToBuy(GoodRecord good, int shelf, int onSale, int stock, int room, Credits credits, int most)
    {
        int pieces = 0;
        while (Buy is BuyLine buy && pieces < most && pieces < onSale && stock + pieces < SimMath.Min(buy.UpTo, room)
            && MarketPrices.PriceAt(good, shelf - pieces) < buy.Below && MarketPrices.CostOf(good, shelf, pieces + 1) <= credits
            && !(Sell is SellLine sell && stock + pieces + 1 > sell.Keep && MarketPrices.PriceAt(good, shelf - pieces - 1) > sell.Above))
        {
            pieces++;
        }

        return pieces;
    }
}

/// <summary>Every automatic line of one Side, by Good in the Market's order. Private like its books.</summary>
public sealed class MarketLines
{
    private const int NoLine = -1;

    private readonly GoodLines[] _lines;

    internal MarketLines(SideId side, Market market)
    {
        Side = side;
        _lines = [.. market.Goods.Select(good => new GoodLines(good.Id, null, null))];
    }

    public SideId Side { get; }

    /// <summary>The lines on <paramref name="good"/>, which is on the Market.</summary>
    public GoodLines Of(DefinitionId good) => _lines[IndexOf(good)];

    /// <summary>The Goods with a line, in the Market's order.</summary>
    public ValueList<GoodLines> Set => [.. _lines.Where(lines => lines.Sell != null || lines.Buy != null)];

    internal void SetSell(DefinitionId good, SellLine? line) => _lines[IndexOf(good)] = Of(good) with { Sell = line };

    internal void SetBuy(DefinitionId good, BuyLine? line) => _lines[IndexOf(good)] = Of(good) with { Buy = line };

    internal void Walk(IStateWalker walker)
    {
        for (int i = 0; i < _lines.Length; i++)
        {
            (int keep, Credits above) = _lines[i].Sell is SellLine sell ? (sell.Keep, sell.Above) : (NoLine, default);
            (int upTo, Credits below) = _lines[i].Buy is BuyLine buy ? (buy.UpTo, buy.Below) : (NoLine, default);
            WalkLine(walker, ref keep, ref above);
            WalkLine(walker, ref upTo, ref below);
            if (walker.IsReading)
            {
                _lines[i] = new GoodLines(_lines[i].Good, keep == NoLine ? null : new SellLine(keep, above), upTo == NoLine ? null : new BuyLine(upTo, below));
            }
        }
    }

    private static void WalkLine(IStateWalker walker, ref int amount, ref Credits price)
    {
        long hundredths = price.Hundredths;
        walker.Walk(ref amount);
        walker.Walk(ref hundredths);
        price = new Credits(hundredths);
    }

    private int IndexOf(DefinitionId good) => System.Array.FindIndex(_lines, lines => lines.Good == good);
}
