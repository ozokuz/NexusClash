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
            // A gentleman is no Side, which is all that this can write.
            writer.Write(holder == SideId.Neutral);
            writer.Write(holder == SideId.Neutral ? null : holder);
        }

        writer.Write(shares.Prices.Open.Hundredths);
        writer.Write(shares.Prices.Held.Hundredths);
        writer.Write(shares.Prices.Sale.Hundredths);
        writer.Write(shares.WaitTicks);
        writer.Write(shares.PricePerMille);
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
            bool isDisguised = reader.ReadBool();
            holders[i] = reader.ReadOptionalSide() ?? (isDisguised ? SideId.Neutral : null);
        }

        return new SideSharesView([.. holders], new SharePrices(ReadCredits(reader), ReadCredits(reader), ReadCredits(reader)), reader.ReadInt32()) { PricePerMille = reader.ReadInt32() };
    }
}
