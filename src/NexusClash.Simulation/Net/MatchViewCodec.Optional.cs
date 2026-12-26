using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Orders;
using NexusClash.Simulation.Views;

namespace NexusClash.Simulation.Net;

/// <summary>The values of a view that may be missing.</summary>
public static partial class MatchViewCodec
{
    private static void WriteOptionalDefinition(PacketWriter writer, DefinitionId? definition)
    {
        writer.Write(definition != null);
        if (definition is DefinitionId value)
        {
            writer.Write(value);
        }
    }

    private static DefinitionId? ReadOptionalDefinition(PacketReader reader) =>
        reader.ReadBool() ? reader.ReadDefinitionId() : null;

    private static void WriteOptionalPoint(PacketWriter writer, RoutePoint? point)
    {
        writer.Write(point.HasValue);
        if (point is RoutePoint value)
        {
            writer.Write((ushort)value.Kind);
            writer.Write(value.Point);
        }
    }

    private static RoutePoint? ReadOptionalPoint(PacketReader reader) =>
        reader.ReadBool() ? new RoutePoint(reader.ReadWideEnum<MatchOrderKind>(), reader.ReadVector3()) : null;

    private static void WriteOptional(PacketWriter writer, int? value)
    {
        writer.Write(value.HasValue);
        if (value is int set)
        {
            writer.Write(set);
        }
    }

    private static void WriteOptional(PacketWriter writer, float? value)
    {
        writer.Write(value.HasValue);
        if (value is float set)
        {
            writer.Write(set);
        }
    }

    private static void WriteOptionalByte(PacketWriter writer, byte? value)
    {
        writer.Write(value.HasValue);
        if (value is byte set)
        {
            writer.Write(set);
        }
    }

    private static void WriteOptionalBool(PacketWriter writer, bool? value) =>
        writer.Write(value switch { null => (byte)2, true => (byte)1, false => (byte)0 });

    private static int? ReadOptionalInt(PacketReader reader) => reader.ReadBool() ? reader.ReadInt32() : null;

    private static float? ReadOptionalFloat(PacketReader reader) => reader.ReadBool() ? reader.ReadSingle() : null;

    private static bool? ReadOptionalBool(PacketReader reader) => reader.ReadByte() switch
    {
        0 => false,
        1 => true,
        2 => null,
        byte other => throw new System.IO.InvalidDataException($"{other} is not an optional bool."),
    };
}
