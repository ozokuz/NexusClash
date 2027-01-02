using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Views;

namespace NexusClash.Simulation.Net;

/// <summary>Deposits that are about to come down, and who bought those that came. Two bytes where there are none.</summary>
public static partial class MatchViewCodec
{
    private static void WriteComing(PacketWriter writer, MatchView view)
    {
        writer.WriteCount(view.ComingDeposits.Count);
        foreach (ComingDepositView coming in view.ComingDeposits)
        {
            writer.Write(coming.Id);
            writer.Write(coming.Fill);
            writer.Write(coming.Place);
            writer.Write(coming.Footprint.X);
            writer.Write(coming.Footprint.Y);
            WriteOptional(writer, coming.SecondsLeft);
            writer.Write(coming.Owner);
            writer.Write(coming.IsForSale);
        }

        writer.WriteCount(view.BoughtDeposits.Count);
        foreach (BoughtDepositView bought in view.BoughtDeposits)
        {
            writer.Write(bought.Deposit);
            writer.Write(bought.Owner);
        }
    }

    private static ValueList<ComingDepositView> ReadComing(PacketReader reader)
    {
        var coming = new ComingDepositView[reader.ReadCount()];
        for (int i = 0; i < coming.Length; i++)
        {
            coming[i] = new ComingDepositView(reader.ReadEntityId(), reader.ReadDefinitionId(), reader.ReadVector3(), new System.Numerics.Vector2(reader.ReadSingle(), reader.ReadSingle()), ReadOptionalFloat(reader), reader.ReadOptionalSide(), reader.ReadBool());
        }

        return [.. coming];
    }

    private static ValueList<BoughtDepositView> ReadBoughtDeposits(PacketReader reader)
    {
        var bought = new BoughtDepositView[reader.ReadCount()];
        for (int i = 0; i < bought.Length; i++)
        {
            bought[i] = new BoughtDepositView(reader.ReadEntityId(), reader.ReadSide());
        }

        return [.. bought];
    }
}
