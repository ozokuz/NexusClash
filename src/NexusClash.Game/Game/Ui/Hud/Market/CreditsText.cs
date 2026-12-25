using System;
using System.Globalization;
using NexusClash.Simulation.Economy;

namespace NexusClash.Ui.Hud.Market;

/// <summary>How the HUD writes Credits, and reads the prices a player types.</summary>
public static class CreditsText
{
    private const decimal PerCredit = 100m;

    /// <summary>With one decimal, for prices, which move by less than a Credit.</summary>
    public static string Exact(Credits credits) => Math.Round(credits.Hundredths / PerCredit, 1).ToString("0.0", CultureInfo.InvariantCulture);

    /// <summary>With two decimals, for Freight, which is a small part of a Credit.</summary>
    public static string Fine(Credits credits) => (credits.Hundredths / 100m).ToString("0.00", CultureInfo.InvariantCulture);

    /// <summary>In whole Credits, for what a Side has.</summary>
    public static string Whole(Credits credits) => credits.Whole.ToString(CultureInfo.InvariantCulture);

    /// <summary>With the decimals it has and no more, for a price somebody chose.</summary>
    public static string Typed(Credits credits) => (credits.Hundredths / PerCredit).ToString("0.##", CultureInfo.InvariantCulture);

    /// <summary>The price in <paramref name="text"/>, up to the highest one a Good may have; null when it is none.</summary>
    public static Credits? Parse(string text) =>
        decimal.TryParse(text.Replace(',', '.'), NumberStyles.AllowDecimalPoint, CultureInfo.InvariantCulture, out decimal credits)
            && credits <= MarketPrices.MaxPrice
            ? new Credits((long)Math.Round(credits * PerCredit))
            : null;
}
