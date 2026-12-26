using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Matches;
using NexusClash.Simulation.Statecraft;
using NexusClash.Simulation.Views;

namespace NexusClash.Simulation.Net;

/// <summary>What Sides do about each other with what research opened.</summary>
public static partial class MatchViewCodec
{
    private static void WriteStatecraft(PacketWriter writer, MatchView view) => WriteEars(writer, view.Ears);

    private static MatchView ReadStatecraft(PacketReader reader, MatchView view) => view with { Ears = ReadEars(reader) };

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
