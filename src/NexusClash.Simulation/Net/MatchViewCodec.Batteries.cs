using NexusClash.Simulation.Units;
using NexusClash.Simulation.Views;

namespace NexusClash.Simulation.Net;

/// <summary>Batteries and who charges where, which their Team knows of.</summary>
public static partial class MatchViewCodec
{
    private static void WriteBattery(PacketWriter writer, BatteryView? battery)
    {
        writer.Write(battery != null);
        if (battery != null)
        {
            writer.Write((ushort)battery.PerMille);
            writer.Write((ushort)SimMath.Min(battery.SecondsLeft, ushort.MaxValue));
            writer.Write(battery.AutoCharge);
            writer.Write(battery.GoesOn);
            writer.Write((byte)battery.Phase);
            writer.Write((byte)battery.Trouble);
        }
    }

    private static BatteryView? ReadBattery(PacketReader reader) => reader.ReadBool()
        ? new BatteryView(reader.ReadUInt16(), reader.ReadUInt16(), reader.ReadBool(), reader.ReadBool(), reader.ReadEnum<ChargePhase>(), reader.ReadEnum<ChargeTrouble>())
        : null;

    private static void WriteCharging(PacketWriter writer, ChargingView? charging)
    {
        writer.Write(charging != null);
        if (charging != null)
        {
            writer.Write(charging.Pads);
            writer.Write(charging.Charging);
            writer.Write(charging.Coming);
            writer.Write((byte)charging.SharePercent);
        }
    }

    private static ChargingView? ReadCharging(PacketReader reader) => reader.ReadBool()
        ? new ChargingView(reader.ReadInt32(), reader.ReadInt32(), reader.ReadInt32(), reader.ReadByte())
        : null;
}
