using NexusClash.Simulation.Units;
using NexusClash.Simulation.Views;

namespace NexusClash.Simulation.Net;

/// <summary>The air people carry on the wire. One byte stands for a Unit that needs none.</summary>
public static partial class MatchViewCodec
{
    private static void WriteAir(PacketWriter writer, AirView? air)
    {
        writer.Write(air != null);
        if (air != null)
        {
            writer.Write((ushort)air.PerMille);
            writer.Write((ushort)SimMath.Min(air.SecondsLeft, ushort.MaxValue));
            writer.Write(air.GoesOn);
            writer.Write((byte)air.Phase);
            writer.Write((byte)air.Trouble);
        }
    }

    private static AirView? ReadAir(PacketReader reader) => reader.ReadBool()
        ? new AirView(reader.ReadUInt16(), reader.ReadUInt16(), reader.ReadBool(), reader.ReadEnum<AirPhase>(), reader.ReadEnum<AirTrouble>())
        : null;
}
