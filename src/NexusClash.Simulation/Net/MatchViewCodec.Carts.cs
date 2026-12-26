using NexusClash.Simulation.Carts;
using NexusClash.Simulation.Views;

namespace NexusClash.Simulation.Net;

/// <summary>Carts, lines, crossings and Cart Yards on the wire.</summary>
public static partial class MatchViewCodec
{
    private static void WriteCarts(PacketWriter writer, CartsView? view)
    {
        writer.Write(view != null);
        if (view == null)
        {
            return;
        }

        writer.WriteCount(view.Carts.Count);
        foreach (CartView cart in view.Carts)
        {
            writer.Write(cart.Id);
            writer.Write(cart.Side);
            writer.Write(cart.Position);
            writer.Write(cart.Yaw);
            writer.WriteCompact(cart.Hp);
            writer.WriteCompact(cart.MaxHp);
            WriteLoad(writer, cart.Load);
            writer.Write(cart.IsBroken);
            writer.Write(cart.IsWaiting);
            writer.Write(cart.Puller);
            writer.Write(cart.HasBeast);
            writer.Write(cart.Deal);
            writer.Write(cart.IsInConvoy);
            writer.Write(cart.IsTaken);
            writer.Write(cart.Detail != null);
            if (cart.Detail is CartDetail detail)
            {
                writer.Write(detail.Line);
                writer.Write((byte)detail.Activity);
                writer.Write(detail.Goal);
                writer.WriteCompact(detail.WaitsAt);
                writer.Write(detail.SecondsWaited);
            }
        }

        writer.WriteCount(view.Lines.Count);
        foreach (LineView line in view.Lines)
        {
            writer.Write(line.Id);
            writer.Write(line.Side);
            writer.Write(line.From);
            writer.Write(line.To);
            writer.Write(line.Good);
            writer.WriteOptional(line.ReturnGood);
            writer.WriteCompact(line.Wanted);
            writer.WriteCompact(line.Carts);
            writer.WriteCompact(line.Delivered);
            writer.WriteCompact(line.LastDelivered);
            writer.WriteCompact(line.Returned);
            writer.WriteCompact(line.LastReturned);
            writer.WriteCompact(line.DepartEvery);
            writer.WriteCompact(line.LeavesIn);
            writer.WriteCompact(line.Escorts);
        }

        writer.WriteCount(view.Crossings.Count);
        foreach (CrossingView crossing in view.Crossings)
        {
            writer.WriteCompact(crossing.Cell);
            writer.WriteCompact(crossing.Waiting);
            writer.Write(crossing.Seconds);
            writer.WriteCompact(crossing.FirstAlongX switch { null => 0, false => 1, true => 2 });
        }
    }

    private static CartsView? ReadCarts(PacketReader reader)
    {
        if (!reader.ReadBool())
        {
            return null;
        }

        var carts = new CartView[reader.ReadCount()];
        for (int i = 0; i < carts.Length; i++)
        {
            carts[i] = new CartView(
                reader.ReadEntityId(), reader.ReadSide(), reader.ReadVector3(), reader.ReadSingle(), (int)reader.ReadCompact(), (int)reader.ReadCompact(),
                ReadLoad(reader), reader.ReadBool(), reader.ReadBool())
            {
                Puller = reader.ReadEntityId(),
                HasBeast = reader.ReadBool(),
                Deal = reader.ReadEntityId(),
                IsInConvoy = reader.ReadBool(),
                IsTaken = reader.ReadBool(),
                Detail = reader.ReadBool()
                    ? new CartDetail(reader.ReadEntityId(), reader.ReadEnum<CartActivity>(), reader.ReadEntityId(), (int)reader.ReadCompact(), reader.ReadSingle())
                    : null,
            };
        }

        var lines = new LineView[reader.ReadCount()];
        for (int i = 0; i < lines.Length; i++)
        {
            lines[i] = new LineView(
                reader.ReadEntityId(), reader.ReadSide(), reader.ReadEntityId(), reader.ReadEntityId(), reader.ReadDefinitionId(),
                reader.ReadOptionalDefinitionId(), (int)reader.ReadCompact(), (int)reader.ReadCompact())
            {
                Delivered = (int)reader.ReadCompact(),
                LastDelivered = (int)reader.ReadCompact(),
                Returned = (int)reader.ReadCompact(),
                LastReturned = (int)reader.ReadCompact(),
                DepartEvery = (int)reader.ReadCompact(),
                LeavesIn = (int)reader.ReadCompact(),
                Escorts = (int)reader.ReadCompact(),
            };
        }

        var crossings = new CrossingView[reader.ReadCount()];
        for (int i = 0; i < crossings.Length; i++)
        {
            crossings[i] = new CrossingView(
                (int)reader.ReadCompact(), (int)reader.ReadCompact(), reader.ReadSingle(), reader.ReadCompact() switch { 1 => false, 2 => true, _ => null });
        }

        return new CartsView([.. carts], [.. lines], [.. crossings]);
    }

    private static void WriteCartYard(PacketWriter writer, CartYardView? yard)
    {
        writer.Write(yard != null);
        if (yard != null)
        {
            writer.WriteCompact(yard.Wanted);
            writer.Write(yard.Progress ?? -1f);
            writer.Write(yard.SecondsLeft);
            writer.WriteCompact(yard.SideCarts);
            writer.WriteCompact(yard.MostCarts);
        }
    }

    private static CartYardView? ReadCartYard(PacketReader reader) => reader.ReadBool()
        ? new CartYardView((int)reader.ReadCompact(), reader.ReadSingle() is >= 0f and float progress ? progress : null, reader.ReadSingle(), (int)reader.ReadCompact(), (int)reader.ReadCompact())
        : null;
}
