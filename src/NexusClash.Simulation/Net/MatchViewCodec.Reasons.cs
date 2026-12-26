using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Orders;
using NexusClash.Simulation.Reasons;

namespace NexusClash.Simulation.Net;

/// <summary>Why a building stands still. A step is sent the same whatever its kind, and a kind the reader doesn't know is no error.</summary>
public static partial class MatchViewCodec
{
    private const int MaxHelps = 8;

    private static void WriteStandstill(PacketWriter writer, Standstill? standstill)
    {
        writer.WriteCount(standstill?.Steps.Count ?? 0);
        if (standstill == null)
        {
            return;
        }

        foreach (ReasonStep step in standstill.Steps)
        {
            writer.Write((ushort)step.Kind);
            writer.Write(step.At);
            writer.Write(step.Other);
            writer.WriteOptional(step.Good);
            writer.Write(step.Amount);
            writer.Write(step.OutOf);
            writer.Write(step.Place != null);
            if (step.Place is System.Numerics.Vector3 place)
            {
                writer.Write(place);
            }
        }

        writer.Write((byte)standstill.Weight);
        writer.WriteCount(standstill.Helps.Count);
        foreach (MatchOrder help in standstill.Helps)
        {
            OrderCodec.Write(writer, new TaggedOrder(OrderTag.None, help));
        }
    }

    private static Standstill? ReadStandstill(PacketReader reader)
    {
        var steps = new ReasonStep[reader.ReadCount()];
        if (steps.Length == 0)
        {
            return null;
        }

        for (int i = 0; i < steps.Length; i++)
        {
            steps[i] = new ReasonStep((ReasonKind)reader.ReadUInt16(), reader.ReadEntityId())
            {
                Other = reader.ReadEntityId(),
                Good = reader.ReadOptionalDefinitionId(),
                Amount = reader.ReadInt32(),
                OutOf = reader.ReadInt32(),
                Place = reader.ReadBool() ? reader.ReadVector3() : null,
            };
        }

        StandstillWeight weight = reader.ReadEnum<StandstillWeight>();
        var helps = new MatchOrder[reader.ReadCount(MaxHelps)];
        for (int i = 0; i < helps.Length; i++)
        {
            MatchOrder help = OrderCodec.Read(reader).Order;
            helps[i] = help with { Units = ValueList.Create<Matches.EntityId>([.. help.Units]) };
        }

        return new Standstill([.. steps], weight, [.. helps]);
    }
}
