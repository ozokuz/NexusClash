using NexusClash.Simulation.MapGeneration;

namespace NexusClash.Simulation.Net;

/// <summary>
/// What a LAN Guest sends on joining: its build's label and the simulation and Map generator
/// versions. A seed only builds the same Map, and orders only mean the same, within one pair of
/// versions (ADR 0008, ADR 0011), so the Host turns away any mismatch.
/// </summary>
public sealed record Handshake(string Build, int SimulationVersion, int MapGeneratorVersion)
{
    /// <summary>This build's handshake under <paramref name="build"/>.</summary>
    public static Handshake Current(string build) =>
        new(build, Simulation.SimulationVersion.Current, MapGenerator.Version);

    public void Write(PacketWriter writer)
    {
        System.ArgumentNullException.ThrowIfNull(writer);
        writer.Write(Build);
        writer.Write(SimulationVersion);
        writer.Write(MapGeneratorVersion);
    }

    public static Handshake Read(PacketReader reader)
    {
        System.ArgumentNullException.ThrowIfNull(reader);
        return new Handshake(reader.ReadString(), reader.ReadInt32(), reader.ReadInt32());
    }
}
