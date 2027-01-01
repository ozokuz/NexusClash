using System.Numerics;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Economy;
using NexusClash.Simulation.Matches;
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

    private static void WriteCards(PacketWriter writer, ValueList<CardView> cards)
    {
        writer.WriteCount(cards.Count);
        foreach (CardView card in cards)
        {
            writer.Write(card.Id);
            writer.Write(card.Card);
            writer.Write(card.Target.Building);
            writer.Write(card.Target.Side);
            writer.WriteOptional(card.Target.Good);
            writer.Write(card.Target.Stake);
            WriteGround(writer, card.Target.Ground);
            writer.Write(card.StartsInSeconds);
            writer.Write(card.SecondsLeft != null);
            if (card.SecondsLeft is float left)
            {
                writer.Write(left);
            }

            writer.Write(card.UsesLeft);
            writer.Write(card.Hidden);
            writer.WriteOptional(card.Named);
            writer.Write(card.SecondsToNaming);
            writer.WriteCount(card.Chosen.Count);
            foreach (EntityId building in card.Chosen)
            {
                writer.Write(building);
            }
            writer.Write(card.IsAfter);
        }
    }

    private static ValueList<CardView> ReadCards(PacketReader reader)
    {
        var cards = new CardView[reader.ReadCount()];
        for (int i = 0; i < cards.Length; i++)
        {
            cards[i] = new CardView(
                reader.ReadEntityId(),
                reader.ReadDefinitionId(),
                new CardTarget(reader.ReadEntityId(), reader.ReadOptionalSide(), reader.ReadOptionalDefinitionId(), reader.ReadEntityId(), ReadGround(reader)),
                reader.ReadSingle(),
                reader.ReadBool() ? reader.ReadSingle() : null)
            {
                UsesLeft = reader.ReadInt32(),
                Hidden = reader.ReadInt32(),
                Named = reader.ReadOptionalDefinitionId(),
                SecondsToNaming = reader.ReadSingle(),
                Chosen = ReadEntityIds(reader),
                IsAfter = reader.ReadBool(),
            };
        }

        return [.. cards];
    }

    private static void WriteEntityIds(PacketWriter writer, ValueList<EntityId> ids)
    {
        writer.WriteCount(ids.Count);
        foreach (EntityId id in ids)
        {
            writer.Write(id);
        }
    }

    private static ValueList<EntityId> ReadEntityIds(PacketReader reader)
    {
        var ids = new EntityId[reader.ReadCount()];
        for (int i = 0; i < ids.Length; i++)
        {
            ids[i] = reader.ReadEntityId();
        }

        return [.. ids];
    }

    private static void WriteGround(PacketWriter writer, Vector3? ground)
    {
        writer.Write(ground != null);
        if (ground is Vector3 place)
        {
            writer.Write(place);
        }
    }

    private static Vector3? ReadGround(PacketReader reader) => reader.ReadBool() ? reader.ReadVector3() : null;

    private static void WriteTells(PacketWriter writer, ValueList<TellView> tells)
    {
        writer.WriteCount(tells.Count);
        foreach (TellView tell in tells)
        {
            writer.Write(tell.Id);
            writer.Write(tell.Scheme);
            writer.Write(tell.Victim);
            writer.Write((byte)tell.Place);
            writer.Write(tell.Building);
            writer.Write(tell.SecondsLeft);
            writer.Write(tell.Sender);
            WriteGround(writer, tell.Ground);
        }
    }

    private static ValueList<TellView> ReadTells(PacketReader reader)
    {
        var tells = new TellView[reader.ReadCount()];
        for (int i = 0; i < tells.Length; i++)
        {
            tells[i] = new TellView(
                reader.ReadEntityId(), reader.ReadDefinitionId(), reader.ReadOptionalSide(), reader.ReadEnum<TellPlace>(), reader.ReadEntityId(), reader.ReadSingle(), reader.ReadOptionalSide())
            {
                Ground = ReadGround(reader),
            };
        }

        return [.. tells];
    }
}
