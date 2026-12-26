using NexusClash.Simulation.Power;
using NexusClash.Simulation.Views;

namespace NexusClash.Simulation.Net;

/// <summary>Ways of working that research opened, on the wire. One byte stands for a building with none of them.</summary>
public static partial class MatchViewCodec
{
    private const byte Tied = 1;
    private const byte RestsForPartner = 2;
    private const byte Shakes = 4;
    private const byte Driven = 8;
    private const byte Turns = 16;
    private const byte HasPressure = 32;
    private const byte Rushed = 64;

    private const byte HasSettlement = 128;

    // With the kind of spot.
    private const byte IsLocked = 64;
    private const byte RunsWild = 128;

    private static void WriteKnowHow(PacketWriter writer, KnowHowView? view)
    {
        if (view == null)
        {
            writer.Write((byte)0);
            return;
        }

        writer.Write((byte)((view.IsTied ? Tied : 0) | (view.RestsForPartner ? RestsForPartner : 0) | (view.SecondsToFallIn != null ? Shakes : 0)
            | (view.DrivenPercent > 0 ? Driven : 0) | (IsWheel(view) ? Turns : 0) | (view.Pressure != null ? HasPressure : 0) | (view.RushSeconds != null ? Rushed : 0) | (SettlementFlagsOf(view) != 0 ? HasSettlement : 0)));
        if (view.IsTied)
        {
            writer.Write(view.Partner);
        }

        if (view.SecondsToFallIn is int left)
        {
            writer.Write((ushort)left);
        }

        if (view.DrivenPercent > 0)
        {
            writer.Write((ushort)view.DrivenPercent);
        }

        if (IsWheel(view))
        {
            writer.Write((byte)((int)view.Spot | (view.IsLocked ? IsLocked : 0) | (view.RunsWild ? RunsWild : 0)));
        }

        if (view.RushSeconds is int rush)
        {
            writer.Write((ushort)rush);
        }

        if (view.Pressure is PressureView pressure)
        {
            writer.Write((byte)pressure.Percent);
            writer.Write((byte)((pressure.IsRed ? 1 : 0) | (pressure.WantsRed ? 2 : 0) | (pressure.HasCracked ? 4 : 0)));
        }

        if (SettlementFlagsOf(view) != 0)
        {
            WriteSettlement(writer, view);
        }
    }

    private static bool IsWheel(KnowHowView view) => view.Spot != DriveSpot.None || view.IsLocked || view.RunsWild;

    private static KnowHowView? ReadKnowHow(PacketReader reader)
    {
        byte flags = reader.ReadByte();
        if (flags == 0)
        {
            return null;
        }

        KnowHowView view = new()
        {
            IsTied = (flags & Tied) != 0,
            Partner = (flags & Tied) != 0 ? reader.ReadEntityId() : default,
            RestsForPartner = (flags & RestsForPartner) != 0,
            SecondsToFallIn = (flags & Shakes) != 0 ? reader.ReadUInt16() : null,
            DrivenPercent = (flags & Driven) != 0 ? reader.ReadUInt16() : 0,
        };
        if ((flags & Turns) != 0)
        {
            byte wheel = reader.ReadByte();
            view = view with { Spot = (DriveSpot)(wheel & ~(IsLocked | RunsWild)), IsLocked = (wheel & IsLocked) != 0, RunsWild = (wheel & RunsWild) != 0 };
        }

        view = (flags & Rushed) != 0 ? view with { RushSeconds = reader.ReadUInt16() } : view;
        if ((flags & HasPressure) != 0)
        {
            int percent = reader.ReadByte();
            byte needle = reader.ReadByte();
            view = view with { Pressure = new PressureView(percent, (needle & 1) != 0, (needle & 2) != 0, (needle & 4) != 0) };
        }

        return (flags & HasSettlement) != 0 ? ReadSettlement(reader, view) : view;
    }
}
