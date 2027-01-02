using NexusClash.Simulation.Views;
using NexusClash.Simulation.Weather;

namespace NexusClash.Simulation.Net;

/// <summary>The Weather on the wire. One byte stands for it, and one for each Side, in a match without a cycle.</summary>
public static partial class MatchViewCodec
{
    private static void WriteWeather(PacketWriter writer, WeatherView? weather)
    {
        writer.Write(weather != null);
        if (weather == null)
        {
            return;
        }

        writer.Write((byte)weather.Phase);
        writer.Write(weather.Number);
        writer.Write(weather.SecondsLeft);
        writer.Write(weather.PhaseSeconds);
        writer.Write(weather.Strength);
        writer.Write((byte)weather.WorseHalves);
        writer.Write((byte)weather.WorsePercent);
        writer.Write(weather.IsHeldBack);
        writer.Write(weather.IsUnnamed);
        WriteOptional(writer, weather.WindYaw);
        writer.Write(weather.IsMuddy);
        writer.Write((byte)weather.SightPercent);
        writer.WriteCount(weather.Coming.Count);
        foreach (ComingStormView storm in weather.Coming)
        {
            writer.Write(storm.Number);
            writer.Write(storm.Strength);
            writer.Write(storm.WindYaw);
        }

        writer.WriteCount(weather.Strikes.Count);
        foreach (StrikeMarkView mark in weather.Strikes)
        {
            writer.Write(mark.Target);
            writer.Write(mark.Place);
            writer.Write(mark.IsGrounded);
        }
    }

    private static WeatherView? ReadWeather(PacketReader reader)
    {
        if (!reader.ReadBool())
        {
            return null;
        }

        WeatherView weather = new(reader.ReadEnum<WeatherPhase>(), reader.ReadInt32(), reader.ReadSingle(), reader.ReadSingle())
        {
            Strength = reader.ReadInt32(),
            WorseHalves = (MapHalves)reader.ReadByte(),
            WorsePercent = reader.ReadByte(),
            IsHeldBack = reader.ReadBool(),
            IsUnnamed = reader.ReadBool(),
            WindYaw = ReadOptionalFloat(reader),
            IsMuddy = reader.ReadBool(),
            SightPercent = reader.ReadByte(),
        };
        var coming = new ComingStormView[reader.ReadCount()];
        for (int i = 0; i < coming.Length; i++)
        {
            coming[i] = new ComingStormView(reader.ReadInt32(), reader.ReadInt32(), reader.ReadSingle());
        }

        var strikes = new StrikeMarkView[reader.ReadCount()];
        for (int i = 0; i < strikes.Length; i++)
        {
            strikes[i] = new StrikeMarkView(reader.ReadEntityId(), reader.ReadVector3(), reader.ReadBool());
        }

        return weather with { Coming = [.. coming], Strikes = [.. strikes] };
    }

    private static void WritePatience(PacketWriter writer, PatienceView? patience)
    {
        writer.Write(patience != null);
        if (patience == null)
        {
            return;
        }

        writer.Write((byte)patience.Left);
        WriteAll(writer, patience.Deeds, deed =>
        {
            writer.Write((byte)deed.Side);
            writer.Write((byte)deed.Kind);
            writer.WriteOptional(deed.Good);
            writer.Write(deed.Amount);
            writer.Write(deed.Points);
        });
    }

    private static PatienceView? ReadPatience(PacketReader reader) => !reader.ReadBool() ? null
        : new PatienceView(reader.ReadByte(), ReadAll(reader, () => new PatienceDeedView((SideId)reader.ReadByte(), (PatienceDeed)reader.ReadByte(), reader.ReadOptionalDefinitionId(), reader.ReadInt32(), reader.ReadInt32())));

    private static void WriteGroundView(PacketWriter writer, GroundView? ground)
    {
        writer.Write(ground != null);
        if (ground == null)
        {
            return;
        }

        writer.Write((byte)ground.Closed);
        writer.WriteCount(ground.Ahead.Count);
        foreach (GroundChangeView change in ground.Ahead)
        {
            writer.Write(change.InSeconds);
            writer.Write((byte)change.Closed);
            writer.Write(change.IsStorm);
        }

        writer.WriteCount(ground.Islands.Count);
        foreach (IslandView island in ground.Islands)
        {
            writer.Write((byte)island.Mark);
            writer.Write(island.Center);
            writer.Write((byte)island.Percent);
            writer.Write(island.Leans);
            writer.Write(island.Falls);
        }

        WriteAll(writer, ground.Gates, gate =>
        {
            writer.Write((byte)gate.Mark);
            writer.Write(gate.Place);
            writer.Write(gate.IsShut);
        });
    }

    private static GroundView? ReadGroundView(PacketReader reader)
    {
        if (!reader.ReadBool())
        {
            return null;
        }

        int closed = reader.ReadByte();
        var ahead = new GroundChangeView[reader.ReadCount()];
        for (int i = 0; i < ahead.Length; i++)
        {
            ahead[i] = new GroundChangeView(reader.ReadSingle(), reader.ReadByte(), reader.ReadBool());
        }

        var islands = new IslandView[reader.ReadCount()];
        for (int i = 0; i < islands.Length; i++)
        {
            islands[i] = new IslandView(reader.ReadByte(), reader.ReadVector3(), reader.ReadByte(), reader.ReadBool(), reader.ReadBool());
        }

        return new GroundView(closed, [.. ahead])
        {
            Islands = [.. islands],
            Gates = ReadAll(reader, () => new GroundGateView(reader.ReadByte(), reader.ReadVector3(), reader.ReadBool())),
        };
    }

    private static void WriteShelter(PacketWriter writer, SideShelterView? shelter)
    {
        writer.Write(shelter != null);
        if (shelter == null)
        {
            return;
        }

        writer.Write(shelter.Places);
        writer.Write(shelter.FreePlaces);
        writer.Write(shelter.Outside);
        writer.Write(shelter.IsBellOn);
        writer.Write(shelter.Farthest);
        writer.Write(shelter.HasVane);
    }

    private static SideShelterView? ReadShelter(PacketReader reader) => reader.ReadBool()
        ? new SideShelterView(reader.ReadInt32(), reader.ReadInt32(), reader.ReadInt32(), reader.ReadBool()) { Farthest = reader.ReadEntityId(), HasVane = reader.ReadBool() }
        : null;
}
