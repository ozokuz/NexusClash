using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Views;

namespace NexusClash.Simulation.Net;

/// <summary>The Back Market and Schemes on the wire.</summary>
public static partial class MatchViewCodec
{
    private static void WriteBackMarket(PacketWriter writer, BackMarketView? market)
    {
        writer.Write(market != null);
        if (market == null)
        {
            return;
        }

        writer.WriteCount(market.Slots.Count);
        foreach (StallSlotView slot in market.Slots)
        {
            writer.Write(slot.Offer);
            writer.WriteOptional(slot.Scheme);
            writer.Write(slot.SecondsToNext);
        }
    }

    private static BackMarketView? ReadBackMarket(PacketReader reader)
    {
        if (!reader.ReadBool())
        {
            return null;
        }

        var slots = new StallSlotView[reader.ReadCount()];
        for (int i = 0; i < slots.Length; i++)
        {
            slots[i] = new StallSlotView(reader.ReadEntityId(), reader.ReadOptionalDefinitionId(), reader.ReadSingle());
        }

        return new BackMarketView([.. slots]);
    }

    private static void WritePocket(PacketWriter writer, PocketView? pocket)
    {
        writer.Write(pocket != null);
        if (pocket == null)
        {
            return;
        }

        writer.WriteCount(pocket.Held.Count);
        foreach (DefinitionId scheme in pocket.Held)
        {
            writer.Write(scheme);
        }

        writer.Write(pocket.PricePerMille);
    }

    private static PocketView? ReadPocket(PacketReader reader)
    {
        if (!reader.ReadBool())
        {
            return null;
        }

        var held = new DefinitionId[reader.ReadCount()];
        for (int i = 0; i < held.Length; i++)
        {
            held[i] = reader.ReadDefinitionId();
        }

        return new PocketView([.. held], reader.ReadInt32());
    }
}
