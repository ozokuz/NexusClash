using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Matches;
using NexusClash.Simulation.Statecraft;
using NexusClash.Simulation.Views;

namespace NexusClash.Simulation.Net;

/// <summary>What Sides do about each other with what research opened.</summary>
public static partial class MatchViewCodec
{
    private static void WriteStatecraft(PacketWriter writer, MatchView view)
    {
        WriteEars(writer, view.Ears);
        writer.WriteCount(view.Ports.Count);
        foreach (PortView port in view.Ports)
        {
            writer.Write(port.Building);
            writer.Write(port.Side);
            writer.Write(port.Reach);
        }

        WriteAssembly(writer, view.Assembly);
    }

    private static MatchView ReadStatecraft(PacketReader reader, MatchView view) => view with { Ears = ReadEars(reader), Ports = ReadPorts(reader), Assembly = ReadAssembly(reader) };

    private static ValueList<PortView> ReadPorts(PacketReader reader)
    {
        var ports = new PortView[reader.ReadCount()];
        for (int i = 0; i < ports.Length; i++)
        {
            ports[i] = new PortView(reader.ReadEntityId(), reader.ReadSide(), reader.ReadSingle());
        }

        return [.. ports];
    }

    private static void WriteAssembly(PacketWriter writer, AssemblyView? assembly)
    {
        writer.Write(assembly != null);
        if (assembly == null)
        {
            return;
        }

        WriteMotion(writer, assembly.Open);
        WriteMotion(writer, assembly.Law);
        WriteNames(writer, assembly.Laws);
        writer.WriteCount(assembly.Votes.Count);
        foreach (VoteView vote in assembly.Votes)
        {
            writer.Write(vote.Side);
            writer.Write(vote.IsYes);
        }

        writer.WriteCount(assembly.Called.Count);
        foreach (SideId side in assembly.Called)
        {
            writer.Write(side);
        }

        writer.WriteCount(assembly.Breaches.Count);
        foreach (BreachView breach in assembly.Breaches)
        {
            writer.Write(breach.Side);
            writer.Write(breach.Times);
        }

        WriteAll(writer, assembly.Peoples, people =>
        {
            writer.Write(people.People);
            writer.Write(people.With);
        });
    }

    private static AssemblyView? ReadAssembly(PacketReader reader)
    {
        if (!reader.ReadBool())
        {
            return null;
        }

        MotionView? open = ReadMotion(reader);
        MotionView? law = ReadMotion(reader);
        ValueList<DefinitionId> laws = ReadNames(reader);
        var votes = new VoteView[reader.ReadCount()];
        for (int i = 0; i < votes.Length; i++)
        {
            votes[i] = new VoteView(reader.ReadSide(), reader.ReadBool());
        }

        var called = new SideId[reader.ReadCount()];
        for (int i = 0; i < called.Length; i++)
        {
            called[i] = reader.ReadSide();
        }

        var breaches = new BreachView[reader.ReadCount()];
        for (int i = 0; i < breaches.Length; i++)
        {
            breaches[i] = new BreachView(reader.ReadSide(), reader.ReadInt32());
        }

        return new AssemblyView(open, law, laws, [.. votes], [.. called], [.. breaches])
        {
            Peoples = ReadAll(reader, () => new PeopleVoteView(reader.ReadDefinitionId(), reader.ReadSide())),
        };
    }

    private static void WriteMotion(PacketWriter writer, MotionView? motion)
    {
        writer.Write(motion != null);
        if (motion != null)
        {
            writer.Write(motion.Law);
            writer.Write(motion.By);
            writer.Write(motion.Named);
            writer.Write(motion.SecondsLeft != null);
            writer.Write(motion.SecondsLeft ?? 0f);
        }
    }

    private static MotionView? ReadMotion(PacketReader reader)
    {
        if (!reader.ReadBool())
        {
            return null;
        }

        MotionView motion = new(reader.ReadDefinitionId(), reader.ReadSide(), reader.ReadOptionalSide(), null);
        bool isTimed = reader.ReadBool();
        float seconds = reader.ReadSingle();
        return isTimed ? motion with { SecondsLeft = seconds } : motion;
    }

    private static void WriteEars(PacketWriter writer, ValueList<EarView> ears)
    {
        writer.WriteCount(ears.Count);
        foreach (EarView ear in ears)
        {
            writer.Write(ear.Building);
            writer.Write(ear.Owner);
            writer.Write(ear.Of);
            writer.Write(ear.News != null);
            if (ear.News is EarReportView news)
            {
                WriteGoods(writer, news.Stores);
                writer.WriteOptional(news.Makes);
                WriteNames(writer, news.Queue);
                WriteNames(writer, news.Studies);
            }

            writer.Write(ear.Story != null);
            if (ear.Story is EarStory story)
            {
                writer.Write((byte)story.Kind);
                writer.WriteOptional(story.What);
                writer.Write(story.Amount);
            }
        }
    }

    private static ValueList<EarView> ReadEars(PacketReader reader)
    {
        var ears = new EarView[reader.ReadCount()];
        for (int i = 0; i < ears.Length; i++)
        {
            ears[i] = new EarView(reader.ReadEntityId(), reader.ReadSide(), reader.ReadSide())
            {
                News = reader.ReadBool() ? new EarReportView(ReadGoods(reader), reader.ReadOptionalDefinitionId(), ReadNames(reader), ReadNames(reader)) : null,
                Story = reader.ReadBool() ? new EarStory(reader.ReadEnum<EarStoryKind>(), reader.ReadOptionalDefinitionId(), reader.ReadInt32()) : null,
            };
        }

        return [.. ears];
    }

    private static void WriteNames(PacketWriter writer, ValueList<DefinitionId> names)
    {
        writer.WriteCount(names.Count);
        foreach (DefinitionId name in names)
        {
            writer.Write(name);
        }
    }

    private static ValueList<DefinitionId> ReadNames(PacketReader reader)
    {
        var names = new DefinitionId[reader.ReadCount()];
        for (int i = 0; i < names.Length; i++)
        {
            names[i] = reader.ReadDefinitionId();
        }

        return [.. names];
    }
}
