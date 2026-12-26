using System;
using System.IO;
using NexusClash.Simulation.Roads;
using NexusClash.Simulation.Views;

namespace NexusClash.Simulation.Net;

/// <summary>Roads on the wire: as runs of equal cells, since most of a Map has none.</summary>
public static partial class MatchViewCodec
{
    private static void WriteRoads(PacketWriter writer, RoadsView? roads)
    {
        writer.Write(roads != null);
        if (roads == null)
        {
            return;
        }

        writer.Write((ushort)roads.CellsX);
        writer.Write((ushort)roads.CellsZ);
        ReadOnlySpan<byte> left = roads.Codes;
        while (left.Length > 0)
        {
            int length = left.IndexOfAnyExcept(left[0]) is >= 0 and int end ? end : left.Length;
            writer.Write(left[0]);
            writer.WriteCompact(length);
            left = left[length..];
        }

        writer.WriteCount(roads.Plans.Count);
        foreach (RoadPlanView plan in roads.Plans)
        {
            writer.WriteCompact(plan.Cell);
            writer.Write((byte)plan.Side);
            writer.Write(plan.Becomes.Code);
        }
    }

    private static RoadsView? ReadRoads(PacketReader reader)
    {
        if (!reader.ReadBool())
        {
            return null;
        }

        int cellsX = reader.ReadUInt16();
        int cellsZ = reader.ReadUInt16();
        if (cellsX > MaxRoadCells || cellsZ > MaxRoadCells)
        {
            throw new InvalidDataException($"No Map has {cellsX} by {cellsZ} cells.");
        }

        byte[] codes = new byte[cellsX * cellsZ];
        for (int cell = 0; cell < codes.Length;)
        {
            byte code = ReadRoadCode(reader);
            long length = reader.ReadCompact();
            if (length < 1 || length > codes.Length - cell)
            {
                throw new InvalidDataException("A run of road cells ends off the Map.");
            }

            codes.AsSpan(cell, (int)length).Fill(code);
            cell += (int)length;
        }

        var plans = new RoadPlanView[reader.ReadCount()];
        for (int i = 0; i < plans.Length; i++)
        {
            long cell = reader.ReadCompact();
            if (cell < 0 || cell >= codes.Length)
            {
                throw new InvalidDataException("A road is planned off the Map.");
            }

            plans[i] = new RoadPlanView((int)cell, reader.ReadSide(), new RoadCell(ReadRoadCode(reader)));
        }

        return new RoadsView(cellsX, cellsZ, codes, [.. plans]);
    }

    /// <summary>The widest grid a packet may claim, so that a bad one can't ask for much memory.</summary>
    private const int MaxRoadCells = 1024;

    private static byte ReadRoadCode(PacketReader reader) => reader.ReadByte() is < RoadCell.Codes and byte code
        ? code
        : throw new InvalidDataException("No such road.");
}
