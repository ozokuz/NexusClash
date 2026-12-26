using NexusClash.Simulation.Views;

namespace NexusClash.Simulation.Net;

/// <summary>The second half of a <see cref="KnowHowView"/>, sent only where a building has any of it.</summary>
public static partial class MatchViewCodec
{
    private const byte HasRations = 1;
    private const byte HasCellar = 2;
    private const byte HatchShut = 4;

    private static byte SettlementFlagsOf(KnowHowView view) => (byte)((view.Rations != null ? HasRations : 0) | (view.CellarPlaces > 0 ? HasCellar : 0) | (view.IsHatchShut ? HatchShut : 0));

    private static void WriteSettlement(PacketWriter writer, KnowHowView view)
    {
        writer.Write(SettlementFlagsOf(view));
        if (view.Rations is int rations)
        {
            writer.Write((byte)rations);
        }

        if (view.CellarPlaces > 0)
        {
            writer.Write((byte)view.CellarPlaces);
            writer.Write((ushort)view.DiggingSeconds);
        }
    }

    private static KnowHowView ReadSettlement(PacketReader reader, KnowHowView view)
    {
        byte flags = reader.ReadByte();
        view = view with { Rations = (flags & HasRations) != 0 ? reader.ReadByte() : null, IsHatchShut = (flags & HatchShut) != 0 };
        return (flags & HasCellar) != 0 ? view with { CellarPlaces = reader.ReadByte(), DiggingSeconds = reader.ReadUInt16() } : view;
    }
}
