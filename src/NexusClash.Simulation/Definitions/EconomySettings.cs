using System;
using System.Collections.Generic;

namespace NexusClash.Simulation.Definitions;

/// <summary>
/// What a Host changes about the economy of a Match mode, and about its Map events, for one match. Left as it is, everything is as the mode has it. <see cref="Apply"/> puts it in the mode's
/// own rules before the match is made, so the match, its Bots and every Guest go by it without knowing.
/// </summary>
public sealed record EconomySettings
{
    /// <summary>The longest a match can be set to, in seconds.</summary>
    public const int MostSeconds = 24 * 60 * 60;

    /// <summary>The most Credits a Side can be set to start with.</summary>
    public const int MostCredits = 1_000_000;

    /// <summary>When the Closing Bell rings, in seconds; null for when it rings in the mode.</summary>
    public int? LengthSeconds { get; init; }

    /// <summary>The Credits each Side starts with; null for as many as in the mode.</summary>
    public int? OpeningCredits { get; init; }

    /// <summary>False when anybody builds anywhere, without Claims, stakes and Charters.</summary>
    public bool HasClaims { get; init; } = true;

    /// <summary>False when no Trader comes.</summary>
    public bool HasTraders { get; init; } = true;

    /// <summary>False when nobody sells Schemes.</summary>
    public bool HasSchemes { get; init; } = true;

    /// <summary>False when nobody auctions Patents or spare Claims.</summary>
    public bool HasPatents { get; init; } = true;

    /// <summary>False when no shock hits the Market.</summary>
    public bool HasShocks { get; init; } = true;

    /// <summary>How the Map events of the mode are played.</summary>
    public MapEventSettings Events { get; init; } = new();

    /// <summary>True when a match can be played with these numbers; what comes over LAN or from a file may not be.</summary>
    public bool IsSound => LengthSeconds is null or (>= 1 and <= MostSeconds) && OpeningCredits is null or (>= 0 and <= MostCredits) && Events.IsSound;

    /// <summary>
    /// <paramref name="mode"/> as it is played with these settings; the same one when they change nothing or it has nothing they are about. What happens towards the end of a
    /// match, such as cheaper Shares, keeps its distance to the Closing Bell.
    /// </summary>
    public MatchModeRecord Apply(MatchModeRecord mode)
    {
        ArgumentNullException.ThrowIfNull(mode);
        mode = Events.Apply(mode);
        if (mode.Economy is not EconomyRecord economy || this == new EconomySettings())
        {
            return mode;
        }

        economy = economy with
        {
            OpeningCredits = OpeningCredits ?? economy.OpeningCredits,
            Land = HasClaims ? economy.Land : null,
            Traders = HasTraders ? economy.Traders : null,
            Schemes = HasSchemes ? economy.Schemes : null,
            Patents = HasPatents ? economy.Patents : null,
            Shocks = HasShocks ? economy.Shocks : null,
        };
        if (LengthSeconds is int seconds && economy.Buyouts is BuyoutRecord buyouts)
        {
            int later = seconds - buyouts.ClosingBellSeconds;
            economy = economy with
            {
                Buyouts = buyouts with { ClosingBellSeconds = seconds },
                Shares = economy.Shares is ShareRecord shares ? shares with { LatePrices = [.. Moved(shares.LatePrices, later)] } : null,
            };
        }

        return mode with { Economy = economy, Events = mode.Events?.For(economy), Glades = mode.Glades?.For(economy) };
    }

    /// <summary>The <paramref name="prices"/> <paramref name="later"/> seconds later; those that would begin before the match do at its start, still one after the other.</summary>
    private static IEnumerable<LateSharePriceRecord> Moved(IEnumerable<LateSharePriceRecord> prices, int later)
    {
        int last = 0;
        foreach (LateSharePriceRecord price in prices)
        {
            last = SimMath.Max(last + 1, price.FromSeconds + later);
            yield return price with { FromSeconds = last };
        }
    }
}
