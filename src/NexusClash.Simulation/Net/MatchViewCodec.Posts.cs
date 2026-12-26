using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Views;

namespace NexusClash.Simulation.Net;

/// <summary>Beds, watches and gates on the wire. One byte stands for a building with none of them.</summary>
public static partial class MatchViewCodec
{
    private const byte Post = 1;
    private const byte Manned = 2;
    private const byte Lit = 4;
    private const byte Shut = 8;

    private const byte Watching = 16;

    private static void WritePost(PacketWriter writer, PostView? post)
    {
        writer.Write((byte)(post == null ? 0
            : Post | (post.IsManned ? Manned : 0) | (post.IsLampLit ? Lit : 0) | (post.IsShut ? Shut : 0) | (post.WatchRange > 0f ? Watching : 0)));
        if (post is { WatchRange: > 0f })
        {
            writer.Write(post.WatchRange);
        }
    }

    private static PostView? ReadPost(PacketReader reader)
    {
        byte flags = reader.ReadByte();
        return flags == 0 ? null : new PostView((flags & Manned) != 0, (flags & Lit) != 0, (flags & Shut) != 0, (flags & Watching) != 0 ? reader.ReadSingle() : 0f);
    }

    private static void WriteBeams(PacketWriter writer, ValueList<BrokenBeamView> beams)
    {
        writer.WriteCount(beams.Count);
        foreach (BrokenBeamView beam in beams)
        {
            writer.Write(beam.Position);
            writer.Write(beam.IsRoadAlongX);
        }
    }

    private static ValueList<BrokenBeamView> ReadBeams(PacketReader reader)
    {
        var beams = new BrokenBeamView[reader.ReadCount()];
        for (int i = 0; i < beams.Length; i++)
        {
            beams[i] = new BrokenBeamView(reader.ReadVector3(), reader.ReadBool());
        }

        return [.. beams];
    }

    private static void WriteCare(PacketWriter writer, CareView? care)
    {
        writer.Write(care != null);
        if (care != null)
        {
            writer.Write(care.Beds);
            writer.Write(care.Taken);
            WriteOptionalBool(writer, care.WorkersFirst);
        }
    }

    private static CareView? ReadCare(PacketReader reader) => reader.ReadBool() ? new CareView(reader.ReadInt32(), reader.ReadInt32(), ReadOptionalBool(reader)) : null;
}
