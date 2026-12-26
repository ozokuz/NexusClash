using NexusClash.Simulation.Views;

namespace NexusClash.Simulation.Net;

/// <summary>The second half of a <see cref="KnowHowView"/>, sent only where a building has any of it.</summary>
public static partial class MatchViewCodec
{
    private const byte HasRations = 1;

    private static byte SettlementFlagsOf(KnowHowView view) => (byte)(view.Rations != null ? HasRations : 0);

    private static void WriteSettlement(PacketWriter writer, KnowHowView view)
    {
        writer.Write(SettlementFlagsOf(view));
        if (view.Rations is int rations)
        {
            writer.Write((byte)rations);
        }
    }

    private static KnowHowView ReadSettlement(PacketReader reader, KnowHowView view)
    {
        byte flags = reader.ReadByte();
        return view with { Rations = (flags & HasRations) != 0 ? reader.ReadByte() : null };
    }
}
