using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Economy;
using NexusClash.Simulation.Views;

namespace NexusClash.Simulation.Net;

/// <summary>The contract board on the wire.</summary>
public static partial class MatchViewCodec
{
    private static void WriteContracts(PacketWriter writer, ValueList<Contract> contracts)
    {
        writer.WriteCount(contracts.Count);
        foreach (Contract contract in contracts)
        {
            writer.Write(contract.Id);
            writer.Write(contract.Good);
            writer.Write(contract.Amount);
            writer.Write(contract.Each.Hundredths);
            writer.Write(contract.Penalty.Hundredths);
            writer.Write(contract.DueAt);
            writer.Write(contract.Side);
        }
    }

    private static ValueList<Contract> ReadContracts(PacketReader reader)
    {
        var contracts = new Contract[reader.ReadCount()];
        for (int i = 0; i < contracts.Length; i++)
        {
            contracts[i] = new Contract(
                reader.ReadEntityId(),
                reader.ReadDefinitionId(),
                reader.ReadInt32(),
                new Credits(reader.ReadInt64()),
                new Credits(reader.ReadInt64()),
                reader.ReadInt64(),
                reader.ReadOptionalSide());
        }

        return [.. contracts];
    }
}
