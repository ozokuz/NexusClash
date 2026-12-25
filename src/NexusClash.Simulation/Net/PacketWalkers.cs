using System.Numerics;
using NexusClash.Simulation.Matches;

namespace NexusClash.Simulation.Net;

/// <summary>Puts on the wire what a state walk names, for what a view holds in the same form as the match. Whole numbers take as few bytes as they need.</summary>
internal sealed class PacketWritingWalker(PacketWriter writer) : IStateWalker
{
    public bool IsReading => false;

    public void Walk(ref int value) => writer.WriteCompact(value);

    public void Walk(ref long value) => writer.WriteCompact(value);

    public void Walk(ref ulong value) => writer.WriteCompact((long)value);

    public void Walk(ref float value) => writer.Write(value);

    public void Walk(ref bool value) => writer.Write(value);

    public void Walk(ref Vector3 value) => writer.Write(value);

    public void Walk(ref string value) => writer.Write(value);
}

/// <summary>Reads back what a <see cref="PacketWritingWalker"/> wrote.</summary>
internal sealed class PacketReadingWalker(PacketReader reader) : IStateWalker
{
    public bool IsReading => true;

    public void Walk(ref int value) => value = (int)reader.ReadCompact();

    public void Walk(ref long value) => value = reader.ReadCompact();

    public void Walk(ref ulong value) => value = (ulong)reader.ReadCompact();

    public void Walk(ref float value) => value = reader.ReadSingle();

    public void Walk(ref bool value) => value = reader.ReadBool();

    public void Walk(ref Vector3 value) => value = reader.ReadVector3();

    public void Walk(ref string value) => value = reader.ReadString();
}
