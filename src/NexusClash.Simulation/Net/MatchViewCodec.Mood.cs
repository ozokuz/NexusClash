using System.Collections.Generic;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.People;
using NexusClash.Simulation.Views;

namespace NexusClash.Simulation.Net;

/// <summary>Moods and Commons on the wire. One byte stands for a Side or a building without either.</summary>
public static partial class MatchViewCodec
{
    private static void WriteMood(PacketWriter writer, MoodView? mood)
    {
        writer.Write(mood != null);
        if (mood == null)
        {
            return;
        }

        writer.Write((byte)mood.Step);
        writer.WriteCount(mood.Causes.Count);
        foreach (MoodCause cause in mood.Causes)
        {
            writer.Write((byte)cause.Kind);
            writer.Write(cause.Steps);
            WriteOptionalDefinition(writer, cause.Good);
            writer.Write(cause.Amount);
            writer.Write(cause.OutOf);
            writer.Write((byte)cause.Need);
            writer.Write((byte)cause.Wants);
        }

        writer.WriteCount(mood.Comforts.Count);
        foreach (ComfortView comfort in mood.Comforts)
        {
            writer.Write(comfort.Good);
            writer.Write(comfort.IsHad);
            writer.Write(comfort.Cycles);
            writer.Write(comfort.IsHabit);
        }

        writer.Write(mood.Wish != null);
        if (mood.Wish is WishView wish)
        {
            writer.Write(wish.People);
            WriteOptionalDefinition(writer, wish.Good);
            writer.Write(wish.Amount);
            writer.Write(wish.Brought);
            writer.Write(wish.SecondsLeft);
            writer.Write(wish.IsPromised);
        }
    }

    private static MoodView? ReadMood(PacketReader reader)
    {
        if (!reader.ReadBool())
        {
            return null;
        }

        MoodStep step = reader.ReadEnum<MoodStep>();
        List<MoodCause> causes = [];
        for (int i = reader.ReadCount(); i > 0; i--)
        {
            causes.Add(new MoodCause(reader.ReadEnum<MoodCauseKind>(), reader.ReadInt32(), ReadOptionalDefinition(reader), reader.ReadInt32(), reader.ReadInt32(), reader.ReadEnum<TierNeedKind>()) { Wants = reader.ReadEnum<NeedKind>() });
        }

        List<ComfortView> comforts = [];
        for (int i = reader.ReadCount(); i > 0; i--)
        {
            comforts.Add(new ComfortView(reader.ReadDefinitionId(), reader.ReadBool(), reader.ReadInt32(), reader.ReadBool()));
        }

        WishView? wish = reader.ReadBool()
            ? new WishView(reader.ReadInt32(), ReadOptionalDefinition(reader), reader.ReadInt32(), reader.ReadInt32(), reader.ReadInt32(), reader.ReadBool())
            : null;
        return new MoodView(step, [.. causes], [.. comforts], wish);
    }

    private static void WriteCommons(PacketWriter writer, CommonsView? commons)
    {
        writer.Write(commons != null);
        if (commons != null)
        {
            writer.Write(commons.IsLocked);
            writer.WriteCount(commons.Rows.Count);
            foreach (DefinitionId good in commons.Rows)
            {
                writer.Write(good);
            }

            WriteOptional(writer, commons.People);
        }
    }

    private static CommonsView? ReadCommons(PacketReader reader)
    {
        if (!reader.ReadBool())
        {
            return null;
        }

        bool isLocked = reader.ReadBool();
        List<DefinitionId> rows = [];
        for (int i = reader.ReadCount(); i > 0; i--)
        {
            rows.Add(reader.ReadDefinitionId());
        }

        return new CommonsView(isLocked, [.. rows], ReadOptionalInt(reader));
    }
}
