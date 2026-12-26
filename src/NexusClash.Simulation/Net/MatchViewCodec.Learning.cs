using NexusClash.Simulation.Buildings;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Views;

namespace NexusClash.Simulation.Net;

/// <summary>Buildings to learn in, strange places and laboratories that are carried, on the wire. One byte stands for a building that is none.</summary>
public static partial class MatchViewCodec
{
    private const byte Learns = 1;
    private const byte DomeIsOpen = 2;
    private const byte Tests = 4;

    private const byte Copies = 1;
    private const byte IsPacked = 2;
    private const byte LacksComforts = 4;

    private static void WriteLearning(PacketWriter writer, LearningView? view) =>
        writer.Write((byte)(view == null ? 0 : Learns | (view.IsDomeOpen ? DomeIsOpen : 0) | (view.IsTesting ? Tests : 0)));

    private static LearningView? ReadLearning(PacketReader reader) =>
        reader.ReadByte() is not 0 and byte flags ? new LearningView((flags & DomeIsOpen) != 0, (flags & Tests) != 0) : null;

    private static void WriteLearningDetail(PacketWriter writer, LearningDetail? detail)
    {
        writer.Write(detail != null);
        if (detail == null)
        {
            return;
        }

        writer.Write((byte)((detail.Copying != null ? Copies : 0) | (detail.PackedFor != null ? IsPacked : 0) | (detail.HasComforts ? 0 : LacksComforts)));
        if (detail.Copying is int technology)
        {
            writer.Write((byte)technology);
            writer.Write((byte)detail.CopyPercent);
        }

        if (detail.PackedFor is BuildPlacement to)
        {
            writer.Write((byte)detail.PackedPercent!.Value);
            WritePlacement(writer, to);
        }

        writer.Write((byte)detail.Desks);
        writer.Write((byte)detail.Test);
        writer.Write((byte)detail.TestPercent);
        writer.Write((byte)detail.WatchedPercent);
        writer.Write(detail.Place);
        writer.Write((byte)detail.PlacePercent);
    }

    private static LearningDetail? ReadLearningDetail(PacketReader reader)
    {
        if (!reader.ReadBool())
        {
            return null;
        }

        byte flags = reader.ReadByte();
        LearningDetail detail = new() { HasComforts = (flags & LacksComforts) == 0 };
        detail = (flags & Copies) == 0 ? detail : detail with { Copying = reader.ReadByte(), CopyPercent = reader.ReadByte() };
        detail = (flags & IsPacked) == 0 ? detail : detail with { PackedPercent = reader.ReadByte(), PackedFor = ReadPlacement(reader) };
        return detail with
        {
            Desks = reader.ReadByte(),
            Test = reader.ReadByte(),
            TestPercent = reader.ReadByte(),
            WatchedPercent = reader.ReadByte(),
            Place = reader.ReadInt32(),
            PlacePercent = reader.ReadByte(),
        };
    }

    private static void WriteStrangePlaces(PacketWriter writer, MatchView view)
    {
        writer.WriteCount(view.StrangePlaces.Count);
        foreach (StrangePlaceView place in view.StrangePlaces)
        {
            writer.Write(place.Number);
            writer.Write((byte)place.Kind);
            writer.Write(place.Position);
            writer.Write(place.IsTaken);
        }

        writer.WriteCount(view.CarriedBuildings.Count);
        foreach (CarriedBuildingView carried in view.CarriedBuildings)
        {
            writer.Write(carried.First);
            writer.Write(carried.Second);
            writer.Write(carried.Building);
            writer.Write(carried.To != null);
            if (carried.To is BuildPlacement to)
            {
                WritePlacement(writer, to);
            }
        }
    }

    private static MatchView ReadStrangePlaces(PacketReader reader, MatchView view)
    {
        var places = new StrangePlaceView[reader.ReadCount()];
        for (int i = 0; i < places.Length; i++)
        {
            places[i] = new StrangePlaceView(reader.ReadInt32(), reader.ReadEnum<StrangePlaceKind>(), reader.ReadVector3(), reader.ReadBool());
        }

        var carried = new CarriedBuildingView[reader.ReadCount()];
        for (int i = 0; i < carried.Length; i++)
        {
            carried[i] = new CarriedBuildingView(reader.ReadEntityId(), reader.ReadEntityId(), reader.ReadDefinitionId(), reader.ReadBool() ? ReadPlacement(reader) : null);
        }

        return view with { StrangePlaces = [.. places], CarriedBuildings = [.. carried] };
    }

    private static void WritePlacement(PacketWriter writer, BuildPlacement placement)
    {
        writer.Write(placement.GridX);
        writer.Write(placement.GridZ);
        writer.Write((byte)placement.Rotation);
    }

    private static BuildPlacement ReadPlacement(PacketReader reader) => new(reader.ReadInt32(), reader.ReadInt32(), reader.ReadEnum<BuildRotation>());
}
