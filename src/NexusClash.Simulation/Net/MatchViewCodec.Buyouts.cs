using NexusClash.Simulation.Economy;
using NexusClash.Simulation.Views;

namespace NexusClash.Simulation.Net;

/// <summary>Buyouts and the Sides a Seat controls on the wire.</summary>
public static partial class MatchViewCodec
{
    private static void WriteControlled(PacketWriter writer, MatchView view)
    {
        writer.WriteCount(view.Controlled.Count);
        foreach (SideId side in view.Controlled)
        {
            writer.Write(side);
        }
    }

    private static SideId[] ReadControlled(PacketReader reader)
    {
        var sides = new SideId[reader.ReadCount(SideIds.All.Count)];
        for (int i = 0; i < sides.Length; i++)
        {
            sides[i] = reader.ReadSide();
        }

        return sides;
    }

    private static void WriteBuyouts(PacketWriter writer, BuyoutsView? buyouts)
    {
        writer.Write(buyouts != null);
        if (buyouts == null)
        {
            return;
        }

        writer.WriteCount(buyouts.FinalCalls.Count);
        foreach (FinalCall call in buyouts.FinalCalls)
        {
            writer.Write(call.Side);
            writer.Write(call.Buyer);
            writer.Write(call.EndsAt);
        }

        writer.WriteCount(buyouts.Done.Count);
        foreach (Buyout buyout in buyouts.Done)
        {
            writer.Write(buyout.Tick);
            writer.Write(buyout.Side);
            writer.Write(buyout.Buyer);
        }

        writer.Write(buyouts.ClosingBellTick);
        writer.Write(buyouts.HeldPricePerMille);
    }

    private static BuyoutsView? ReadBuyouts(PacketReader reader)
    {
        if (!reader.ReadBool())
        {
            return null;
        }

        var calls = new FinalCall[reader.ReadCount(SideIds.All.Count)];
        for (int i = 0; i < calls.Length; i++)
        {
            calls[i] = new FinalCall(reader.ReadSide(), reader.ReadSide(), reader.ReadInt64());
        }

        var done = new Buyout[reader.ReadCount(SideIds.All.Count)];
        for (int i = 0; i < done.Length; i++)
        {
            done[i] = new Buyout(reader.ReadInt64(), reader.ReadSide(), reader.ReadSide());
        }

        return new BuyoutsView([.. calls], [.. done], reader.ReadInt64(), reader.ReadInt32());
    }
}
