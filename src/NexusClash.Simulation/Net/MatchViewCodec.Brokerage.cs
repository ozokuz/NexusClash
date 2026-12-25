using NexusClash.Simulation.Economy;
using NexusClash.Simulation.Views;

namespace NexusClash.Simulation.Net;

/// <summary>What a Side has going with its broker, on the wire.</summary>
public static partial class MatchViewCodec
{
    private static void WriteBroker(PacketWriter writer, BrokerView? broker)
    {
        writer.Write(broker != null);
        if (broker == null)
        {
            return;
        }

        writer.Write(broker.HasOffice);
        writer.Write(broker.Watched);
        writer.Write(broker.Next);
        writer.Write(broker.ChangesAt);
        writer.Write(broker.Loan != null);
        if (broker.Loan is Loan loan)
        {
            writer.Write(loan.Good);
            writer.Write(loan.Amount);
            writer.Write(loan.Deposit.Hundredths);
            writer.Write(loan.DueAt);
        }
    }

    private static BrokerView? ReadBroker(PacketReader reader) => reader.ReadBool()
        ? new BrokerView(
            reader.ReadBool(),
            reader.ReadOptionalSide(),
            reader.ReadOptionalSide(),
            reader.ReadInt64(),
            reader.ReadBool() ? new Loan(reader.ReadDefinitionId(), reader.ReadInt32(), ReadCredits(reader), reader.ReadInt64()) : null)
        : null;
}
