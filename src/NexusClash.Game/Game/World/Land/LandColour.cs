using Godot;

namespace NexusClash.World.Land;

/// <summary>Lightens and darkens the colours of the land.</summary>
internal static class LandColour
{
    /// <summary><paramref name="colour"/>, <paramref name="shade"/> times as light and solid.</summary>
    public static Color Shaded(this Color colour, float shade) => new(colour.R * shade, colour.G * shade, colour.B * shade);
}
