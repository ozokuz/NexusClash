using NexusClash.Simulation.Economy;
using NexusClash.Simulation.Views;

namespace NexusClash.Simulation.Net;

/// <summary>A Side's Shares on the wire.</summary>
public static partial class MatchViewCodec
{
    private static void WriteShares(PacketWriter writer, SideSharesView? shares)
    {
        writer.Write(shares != null);
        if (shares == null)
        {
            return;
        }

        foreach (SideId? holder in shares.Holders)
        {
            writer.Write(holder);
        }

        writer.Write(shares.Prices.Open.Hundredths);
        writer.Write(shares.Prices.Held.Hundredths);
        writer.Write(shares.Prices.Sale.Hundredths);
        writer.Write(shares.WaitTicks);
    }

    private static SideSharesView? ReadShares(PacketReader reader)
    {
        if (!reader.ReadBool())
        {
            return null;
        }

        var holders = new SideId?[SideShares.Total];
        for (int i = 0; i < holders.Length; i++)
        {
            holders[i] = reader.ReadOptionalSide();
        }

        return new SideSharesView([.. holders], new SharePrices(ReadCredits(reader), ReadCredits(reader), ReadCredits(reader)), reader.ReadInt32());
    }
}
