using Godot;
using NexusClash.Simulation.Net;
using NexusClash.World;

namespace NexusClash.Systems.Lan;

/// <summary>Godot vectors on the core packet writer and reader, as the System.Numerics ones they are.</summary>
public static class PacketGodotVectors
{
    public static void Write(this PacketWriter writer, Vector3 value) => writer.Write(value.ToNumerics());

    public static void Write(this PacketWriter writer, Vector2 value) => writer.Write(new System.Numerics.Vector2(value.X, value.Y));

    public static Vector3 ReadGodotVector3(this PacketReader reader) => reader.ReadVector3().ToGodot();

    public static Vector2 ReadGodotVector2(this PacketReader reader)
    {
        System.Numerics.Vector2 value = reader.ReadVector2();
        return new Vector2(value.X, value.Y);
    }
}
