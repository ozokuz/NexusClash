using System.Collections.Generic;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Goods;
using NexusClash.Simulation.Production;
using NexusClash.Simulation.Views;

namespace NexusClash.Simulation.Net;

/// <summary>What a building makes, on the wire.</summary>
public static partial class MatchViewCodec
{
    private static void WriteFactory(PacketWriter writer, FactoryView? factory)
    {
        writer.Write(factory != null);
        if (factory == null)
        {
            return;
        }

        writer.WriteCount(factory.Waiting.Count);
        foreach (DefinitionId waiting in factory.Waiting)
        {
            writer.Write(waiting);
        }

        writer.Write(factory.Active.HasValue);
        if (factory.Active is DefinitionId active)
        {
            writer.Write(active);
        }

        writer.Write(factory.IsProducing);
        writer.Write(factory.Progress);
        writer.Write(factory.RemainingSeconds);
        writer.Write(factory.IsPaused);
        writer.Write((byte)factory.Block);
        WriteGoods(writer, factory.Missing);
        WriteOptionalDefinition(writer, factory.Recipe);
        WriteOptional(writer, factory.Tiredness);
    }

    private static FactoryView? ReadFactory(PacketReader reader)
    {
        if (!reader.ReadBool())
        {
            return null;
        }

        var waiting = new DefinitionId[reader.ReadCount()];
        for (int i = 0; i < waiting.Length; i++)
        {
            waiting[i] = reader.ReadDefinitionId();
        }

        DefinitionId? active = reader.ReadBool() ? reader.ReadDefinitionId() : null;
        return new FactoryView(
            [.. waiting],
            active,
            reader.ReadBool(),
            reader.ReadSingle(),
            reader.ReadSingle(),
            reader.ReadBool(),
            reader.ReadEnum<ProductionBlock>(),
            ReadGoods(reader),
            ReadOptionalDefinition(reader),
            ReadOptionalFloat(reader));
    }
}
