using System.Numerics;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Power;
using NexusClash.Simulation.Views;

namespace NexusClash.Simulation.Net;

/// <summary>Power on the wire. One byte stands for a building or a Side that has nothing to do with it.</summary>
public static partial class MatchViewCodec
{
    private static void WriteTotals(PacketWriter writer, PowerTotalsView? totals)
    {
        writer.Write(totals != null);
        if (totals != null)
        {
            writer.WriteCompact(totals.Made);
            writer.WriteCompact(totals.Wanted);
            writer.WriteCompact(totals.Used);
            writer.WriteCompact(totals.Stored);
            writer.WriteCompact(totals.Room);
            writer.Write(totals.IsSwitchedOff);
        }
    }

    private static PowerTotalsView? ReadTotals(PacketReader reader) => reader.ReadBool()
        ? new PowerTotalsView(ReadWhole(reader), ReadWhole(reader), ReadWhole(reader), ReadWhole(reader), ReadWhole(reader)) { IsSwitchedOff = reader.ReadBool() }
        : null;

    private static int ReadWhole(PacketReader reader) =>
        reader.ReadCompact() is >= 0 and <= int.MaxValue and long value ? (int)value : throw new System.IO.InvalidDataException("An amount of power is no whole number above zero.");

    private static void WritePower(PacketWriter writer, BuildingPowerView? power)
    {
        writer.Write(power != null);
        if (power == null)
        {
            return;
        }

        writer.Write((byte)power.Look);
        writer.Write(power.IsLit);
        writer.Write((byte)power.ChargePercent);
        writer.Write(power.Detail != null);
        if (power.Detail is not BuildingPowerDetail detail)
        {
            return;
        }

        writer.Write((byte)detail.Circuit);
        writer.WriteCompact(detail.Uses);
        writer.Write((byte)detail.Percent);
        writer.Write(detail.NeedsPower);
        writer.WriteCompact(detail.Makes);
        writer.WriteCompact(detail.Stored);
        writer.WriteCompact(detail.Room);
        WriteTotals(writer, detail.Island);
        writer.Write(detail.ColdStart != null);
        if (detail.ColdStart is ColdStartView cold)
        {
            writer.Write((byte)cold.Workers);
            writer.Write((byte)cold.Coming);
            writer.Write(cold.SecondsLeft);
        }
    }

    private static BuildingPowerView? ReadPower(PacketReader reader)
    {
        if (!reader.ReadBool())
        {
            return null;
        }

        BuildingPowerView power = new(reader.ReadEnum<PowerLook>(), reader.ReadBool(), reader.ReadByte());
        return reader.ReadBool()
            ? power with
            {
                Detail = new BuildingPowerDetail(
                    reader.ReadEnum<PowerCircuit>(), ReadWhole(reader), reader.ReadByte(), reader.ReadBool(), ReadWhole(reader), ReadWhole(reader), ReadWhole(reader),
                    ReadTotals(reader), reader.ReadBool() ? new ColdStartView(reader.ReadByte(), reader.ReadByte(), reader.ReadSingle()) : null),
            }
            : power;
    }

    private static void WriteSmokes(PacketWriter writer, ValueList<Vector3> smokes)
    {
        writer.WriteCount(smokes.Count);
        foreach (Vector3 smoke in smokes)
        {
            writer.Write(smoke);
        }
    }

    private static ValueList<Vector3> ReadSmokes(PacketReader reader)
    {
        var smokes = new Vector3[reader.ReadCount()];
        for (int i = 0; i < smokes.Length; i++)
        {
            smokes[i] = reader.ReadVector3();
        }

        return [.. smokes];
    }
}
