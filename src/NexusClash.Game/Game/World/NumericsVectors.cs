namespace NexusClash.World;

/// <summary>
/// Conversions between the simulation's <c>System.Numerics</c> vectors and Godot's. Both store
/// single-precision X, Y and Z, so a round trip is exact.
/// </summary>
public static class NumericsVectors
{
    public static Godot.Vector3 ToGodot(this System.Numerics.Vector3 value) => new(value.X, value.Y, value.Z);

    public static Godot.Vector2 ToGodot(this System.Numerics.Vector2 value) => new(value.X, value.Y);

    public static System.Numerics.Vector3 ToNumerics(this Godot.Vector3 value) => new(value.X, value.Y, value.Z);

    public static System.Numerics.Vector2 ToNumerics(this Godot.Vector2 value) => new(value.X, value.Y);
}
