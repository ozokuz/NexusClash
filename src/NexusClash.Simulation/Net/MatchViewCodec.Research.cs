using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Views;

namespace NexusClash.Simulation.Net;

/// <summary>Research on the wire, by the numbers of the technologies. One byte stands for a Side in a mode without it.</summary>
public static partial class MatchViewCodec
{
    private const byte NoDeed = byte.MaxValue;

    private static void WriteResearch(PacketWriter writer, ResearchView? research)
    {
        writer.Write(research != null);
        if (research == null)
        {
            return;
        }

        WriteNumbers(writer, research.Totals);
        writer.Write(research.Heard.Bits);
        writer.Write(research.Seen.Bits);
        writer.Write(research.Notes != null);
        if (research.Notes is not ResearchNotesView notes)
        {
            return;
        }

        writer.Write(notes.Shown.Bits);
        writer.Write(notes.Known.Bits);
        writer.Write(notes.HasRushed);
        writer.Write(notes.HasLevied);
        WriteNumbers(writer, notes.Queue);
        writer.WriteCount(notes.Studies.Count);
        foreach (StudyView study in notes.Studies)
        {
            writer.Write((byte)study.Technology);
            writer.Write(study.Knowledge);
            writer.Write(study.Building);
            writer.Write(study.IsOpen);
            writer.Write(study.PerMinute);
        }

        writer.Write(notes.Broken.Bits);
        writer.Write(notes.OutOfReach.Bits);
        writer.Write((byte)(notes.Rations ?? NoDeed));
        writer.WriteCount(notes.Notes.Count);
        foreach (TechnologyNoteView note in notes.Notes)
        {
            writer.Write((byte)note.Technology);
            writer.Write((ushort)note.Price);
            writer.Write((byte)(note.Deed ?? NoDeed));
            writer.Write((ushort)note.Progress);
            writer.Write((byte)note.HeardFrom);
            writer.Write((byte)SimMath.Min(byte.MaxValue, note.SecondsWatched));
        }

        writer.Write(notes.Written.Bits);
        writer.Write(notes.Readable.Bits);
        writer.Write(notes.Kept.Bits);
        writer.Write(notes.Banked);
        writer.Write(notes.BankRoom);
    }

    private static ResearchView? ReadResearch(PacketReader reader)
    {
        if (!reader.ReadBool())
        {
            return null;
        }

        ResearchView research = new(ReadNumbers(reader), new TechnologySet(reader.ReadUInt64())) { Seen = new TechnologySet(reader.ReadUInt64()) };
        if (!reader.ReadBool())
        {
            return research;
        }

        var shown = new TechnologySet(reader.ReadUInt64());
        var known = new TechnologySet(reader.ReadUInt64());
        bool hasRushed = reader.ReadBool();
        bool hasLevied = reader.ReadBool();
        ValueList<int> queue = ReadNumbers(reader);
        var studies = new StudyView[reader.ReadCount()];
        for (int i = 0; i < studies.Length; i++)
        {
            studies[i] = new StudyView(reader.ReadByte(), reader.ReadSingle(), reader.ReadEntityId(), reader.ReadBool(), reader.ReadSingle());
        }

        var broken = new TechnologySet(reader.ReadUInt64());
        var outOfReach = new TechnologySet(reader.ReadUInt64());
        int? rations = reader.ReadByte() is not NoDeed and byte step ? step : null;
        var notes = new TechnologyNoteView[reader.ReadCount()];
        for (int i = 0; i < notes.Length; i++)
        {
            notes[i] = new TechnologyNoteView(reader.ReadByte(), reader.ReadUInt16(), reader.ReadByte() is not NoDeed and byte deed ? deed : null, reader.ReadUInt16(), reader.ReadByte(), reader.ReadByte());
        }

        return research with
        {
            Notes = new ResearchNotesView(shown, known, queue, [.. studies])
            {
                HasRushed = hasRushed,
                HasLevied = hasLevied,
                Broken = broken,
                OutOfReach = outOfReach,
                Rations = rations,
                Notes = [.. notes],
                Written = new TechnologySet(reader.ReadUInt64()),
                Readable = new TechnologySet(reader.ReadUInt64()),
                Kept = new TechnologySet(reader.ReadUInt64()),
                Banked = reader.ReadInt32(),
                BankRoom = reader.ReadInt32(),
            },
        };
    }

    private static void WriteNumbers(PacketWriter writer, ValueList<int> numbers)
    {
        writer.WriteCount(numbers.Count);
        foreach (int number in numbers)
        {
            writer.Write((byte)number);
        }
    }

    private static ValueList<int> ReadNumbers(PacketReader reader)
    {
        int[] numbers = new int[reader.ReadCount()];
        for (int i = 0; i < numbers.Length; i++)
        {
            numbers[i] = reader.ReadByte();
        }

        return [.. numbers];
    }
}
