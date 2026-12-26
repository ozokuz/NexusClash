using NexusClash.Simulation.Views;

namespace NexusClash.Simulation.Net;

/// <summary>Ways of working that research opened, on the wire. One byte stands for a building with none of them.</summary>
public static partial class MatchViewCodec
{
    private const byte Tied = 1;
    private const byte RestsForPartner = 2;
    private const byte Shakes = 4;

    private static void WriteKnowHow(PacketWriter writer, KnowHowView? view)
    {
        if (view == null)
        {
            writer.Write((byte)0);
            return;
        }

        writer.Write((byte)((view.Partner.IsNone ? 0 : Tied) | (view.RestsForPartner ? RestsForPartner : 0) | (view.SecondsToFallIn != null ? Shakes : 0)));
        if (!view.Partner.IsNone)
        {
            writer.Write(view.Partner);
        }

        if (view.SecondsToFallIn is int left)
        {
            writer.Write((ushort)left);
        }
    }

    private static KnowHowView? ReadKnowHow(PacketReader reader)
    {
        byte flags = reader.ReadByte();
        return flags == 0 ? null : new KnowHowView
        {
            Partner = (flags & Tied) != 0 ? reader.ReadEntityId() : default,
            RestsForPartner = (flags & RestsForPartner) != 0,
            SecondsToFallIn = (flags & Shakes) != 0 ? reader.ReadUInt16() : null,
        };
    }
}
