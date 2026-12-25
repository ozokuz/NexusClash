using System;
using System.Globalization;
using NexusClash.Simulation.Economy;

namespace NexusClash.Ui.Hud.Market;

/// <summary>How the HUD writes Credits.</summary>
public static class CreditsText
{
    /// <summary>With one decimal, for prices, which move by less than a Credit.</summary>
    public static string Exact(Credits credits) => Math.Round(credits.Hundredths / 100m, 1).ToString("0.0", CultureInfo.InvariantCulture);

    /// <summary>With two decimals, for Freight, which is a small part of a Credit.</summary>
    public static string Fine(Credits credits) => (credits.Hundredths / 100m).ToString("0.00", CultureInfo.InvariantCulture);

    /// <summary>In whole Credits, for what a Side has.</summary>
    public static string Whole(Credits credits) => credits.Whole.ToString(CultureInfo.InvariantCulture);
}
