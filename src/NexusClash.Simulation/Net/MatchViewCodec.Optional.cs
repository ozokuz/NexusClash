namespace NexusClash.Simulation.Net;

/// <summary>Values that may be missing, on the wire.</summary>
public static partial class MatchViewCodec
{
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
