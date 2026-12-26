using NexusClash.Simulation.Economy;
using NexusClash.Simulation.Views;

namespace NexusClash.Simulation.Net;

/// <summary>A Side's Worth on the wire.</summary>
public static partial class MatchViewCodec
{
    private static void WriteWorth(PacketWriter writer, SideWorthView? worth)
    {
        writer.Write(worth != null);
        if (worth == null)
        {
            return;
        }

        writer.Write(worth.Worth.Hundredths);
        writer.Write(worth.Debt.Hundredths);
        writer.Write(worth.Parts != null);
        if (worth.Parts is WorthBreakdown parts)
        {
            writer.Write(parts.Credits.Hundredths);
            writer.Write(parts.Stockpile.Hundredths);
            writer.Write(parts.Claims.Hundredths);
            writer.Write(parts.Buildings.Hundredths);
            writer.Write(parts.Debt.Hundredths);
            writer.Write(parts.DebtTaken.Hundredths);
            writer.Write(parts.Schemes.Hundredths);
        }
    }

    private static SideWorthView? ReadWorth(PacketReader reader)
    {
        if (!reader.ReadBool())
        {
            return null;
        }

        Credits worth = ReadCredits(reader);
        Credits debt = ReadCredits(reader);
        WorthBreakdown? parts = reader.ReadBool()
            ? new WorthBreakdown(ReadCredits(reader), ReadCredits(reader), ReadCredits(reader), ReadCredits(reader), ReadCredits(reader), ReadCredits(reader)) { Schemes = ReadCredits(reader) }
            : null;
        return new SideWorthView(worth, debt, parts);
    }

    private static Credits ReadCredits(PacketReader reader) => new(reader.ReadInt64());
}
