using System;
using System.Collections.Generic;
using System.Linq;
using NexusClash.Match;
using NexusClash.Simulation;
using NexusClash.Simulation.Economy;

namespace NexusClash.Ui.Hud.Buyouts;

/// <summary>How Final Calls, buyouts and the Closing Bell read, for the HUD and the result screen.</summary>
public static class BuyoutText
{
    /// <summary>"0:40" for the <paramref name="ticks"/> that are left, a begun second counting in full.</summary>
    public static string Clock(long ticks)
    {
        long seconds = (Math.Max(0, ticks) + TickRate.TicksPerSecond - 1) / TickRate.TicksPerSecond;
        return $"{seconds / 60}:{seconds % 60:00}";
    }

    /// <summary>"12:05" for when the tick <paramref name="tick"/> ended, as the match timer shows it.</summary>
    public static string TimeOf(long tick)
    {
        long seconds = (tick + 1) / TickRate.TicksPerSecond;
        return $"{seconds / 60}:{seconds % 60:00}";
    }

    /// <summary>One line for each buyout, in order: "12:05  Orange bought Cyan".</summary>
    public static string Lines(IEnumerable<Buyout> buyouts) => string.Join("\n", buyouts.Select(each => $"{TimeOf(each.Tick)}  {SideNames.Of(each.Buyer)} bought {SideNames.Of(each.Side)}"));

    /// <summary>When <paramref name="branch"/> came to who owns it now: when it was bought, or when the last of its owners was.</summary>
    public static long OwnedSince(IEnumerable<Buyout> buyouts, SideId branch)
    {
        (SideId owner, long since) = (branch, 0);
        foreach (Buyout each in buyouts)
        {
            if (each.Side == owner)
            {
                (owner, since) = (each.Buyer, each.Tick);
            }
        }

        return since;
    }

    /// <summary>"Orange buys Cyan", with "you" for <paramref name="reader"/>, who is null for a Spectator.</summary>
    public static string Offer(SideId buyer, SideId side, SideId? reader) =>
        $"{(buyer == reader ? "You buy" : $"{SideNames.Of(buyer)} buys")} {(side == reader ? "you" : SideNames.Of(side))}";
}
