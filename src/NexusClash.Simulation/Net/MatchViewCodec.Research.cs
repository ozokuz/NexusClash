using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Views;

namespace NexusClash.Simulation.Net;

/// <summary>Research on the wire, by the numbers of the technologies. One byte stands for a Side in a mode without it.</summary>
public static partial class MatchViewCodec
{
    private static void WriteResearch(PacketWriter writer, ResearchView? research)
    {
        writer.Write(research != null);
        if (research == null)
        {
            return;
        }

        WriteNumbers(writer, research.Totals);
        writer.Write(research.Heard.Bits);
        writer.Write(research.Notes != null);
        if (research.Notes is not ResearchNotesView notes)
        {
            return;
        }

        writer.Write(notes.Shown.Bits);
        writer.Write(notes.Known.Bits);
        writer.Write(notes.HasRushed);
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
    }

    private static ResearchView? ReadResearch(PacketReader reader)
    {
        if (!reader.ReadBool())
        {
            return null;
        }

        ResearchView research = new(ReadNumbers(reader), new TechnologySet(reader.ReadUInt64()));
        if (!reader.ReadBool())
        {
            return research;
        }

        var shown = new TechnologySet(reader.ReadUInt64());
        var known = new TechnologySet(reader.ReadUInt64());
        bool hasRushed = reader.ReadBool();
        ValueList<int> queue = ReadNumbers(reader);
        var studies = new StudyView[reader.ReadCount()];
        for (int i = 0; i < studies.Length; i++)
        {
            studies[i] = new StudyView(reader.ReadByte(), reader.ReadSingle(), reader.ReadEntityId(), reader.ReadBool(), reader.ReadSingle());
        }

        return research with { Notes = new ResearchNotesView(shown, known, queue, [.. studies]) { HasRushed = hasRushed } };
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
