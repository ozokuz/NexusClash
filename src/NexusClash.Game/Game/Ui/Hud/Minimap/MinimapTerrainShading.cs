using Godot;
using NexusClash.Simulation.MapGeneration;
using NexusClash.World;

namespace NexusClash.Ui.Hud.Minimap;

/// <summary>
/// How a Map's terrain is drawn from above, shared by the Minimap and Match setup's Map preview:
/// the square area shown around the Map, its orientation (turned in quarter turns to match the
/// viewing side's Start heading), and the shading of each spot — outside the outline, Obstacle or ground, lighter on
/// each Elevation level (Ramps shade smoothly between theirs) and dark along Cliff tops.
/// </summary>
public static class MinimapTerrainShading
{
    /// <summary>How much lighter each Elevation level's ground is drawn than the one below.</summary>
    public const float LevelLightening = 0.16f;

    /// <summary>How much darker a Cliff's top edge is drawn than the ground beside it.</summary>
    public const float CliffDarkening = 0.45f;

    /// <summary>The square world area (min corner, size) shown for a Map of <paramref name="mapSize"/>, centred on the origin.</summary>
    public static (Vector2 Min, Vector2 Size) SquareArea(Vector2 mapSize)
    {
        float side = Mathf.Max(mapSize.X, mapSize.Y);
        Vector2 size = new(side, side);
        return (-size * 0.5f, size);
    }

    /// <summary>
    /// The quarter-turn orientation that best matches a camera facing <paramref name="startHeadingDegrees"/>:
    /// the compass heading (0, 90, 180 or 270) that points to the top of the square. A heading
    /// exactly between two quarters rounds up, so the 45° view gets 90° (+X up).
    /// </summary>
    public static int UpHeadingFor(float startHeadingDegrees)
    {
        return (int)Mathf.PosMod(Mathf.Floor((startHeadingDegrees + 45f) / 90f), 4f) * 90;
    }

    /// <summary>
    /// World point to (u, v) in 0..1 across the square <paramref name="areaMin"/>/<paramref name="areaSize"/>,
    /// with the compass heading <paramref name="upHeading"/> (a multiple of 90°) pointing up (+v).
    /// Right (+u) is the camera's right when it faces that way, so the view is a rotation of the
    /// camera's without mirroring.
    /// </summary>
    public static Vector2 WorldToNormalized(Vector3 world, Vector2 areaMin, Vector2 areaSize, int upHeading)
    {
        if (areaSize.X <= 0f || areaSize.Y <= 0f)
        {
            return Vector2.Zero;
        }

        (Vector2 up, Vector2 right) = Axes(upHeading);
        Vector2 offset = new(world.X - (areaMin.X + areaSize.X * 0.5f), world.Z - (areaMin.Y + areaSize.Y * 0.5f));
        return new Vector2(0.5f + offset.Dot(right) / areaSize.X, 0.5f + offset.Dot(up) / areaSize.X);
    }

    /// <summary>The inverse of <see cref="WorldToNormalized"/>, on the ground plane.</summary>
    public static Vector3 NormalizedToWorld(Vector2 normalized, Vector2 areaMin, Vector2 areaSize, int upHeading)
    {
        (Vector2 up, Vector2 right) = Axes(upHeading);
        Vector2 offset = (right * (normalized.X - 0.5f) + up * (normalized.Y - 0.5f)) * areaSize.X;
        return new Vector3(areaMin.X + areaSize.X * 0.5f + offset.X, 0f, areaMin.Y + areaSize.Y * 0.5f + offset.Y);
    }

    /// <summary>The world point at the centre of texture pixel (<paramref name="px"/>, <paramref name="py"/>) of a square texture.</summary>
    public static Vector3 PixelToWorld(int px, int py, int textureSide, Vector2 areaMin, Vector2 areaSize, int upHeading)
    {
        Vector2 normalized = new((px + 0.5f) / textureSide, 1f - (py + 0.5f) / textureSide);
        return NormalizedToWorld(normalized, areaMin, areaSize, upHeading);
    }

    /// <summary>How much lighter the ground at <paramref name="world"/> is drawn for its height.</summary>
    public static float Lift(MapTerrain terrain, Vector3 world)
    {
        return terrain.HeightAt(world.ToNumerics()) / MapTerrain.LevelHeight * LevelLightening;
    }

    /// <summary><paramref name="color"/> lightened by <paramref name="lift"/>, then darkened on a Cliff top.</summary>
    public static Color Shade(Color color, float lift, bool cliffTop)
    {
        Color shaded = color.Lightened(lift);
        return cliffTop ? shaded.Darkened(CliffDarkening) : shaded;
    }

    /// <summary>True on ground whose cell drops more than a step to a neighbouring cell inside the Map.</summary>
    public static bool IsCliffTop(MapTerrain terrain, Vector3 world)
    {
        if (!terrain.TryWorldToCell(world.ToNumerics(), out int x, out int z))
        {
            return false;
        }

        int cell = terrain.Index(x, z);
        return DropsTo(terrain, cell, x + 1, z) || DropsTo(terrain, cell, x - 1, z)
            || DropsTo(terrain, cell, x, z + 1) || DropsTo(terrain, cell, x, z - 1);
    }

    /// <summary>The world (X, Z) directions of the square's up and right for <paramref name="upHeading"/>.</summary>
    private static (Vector2 Up, Vector2 Right) Axes(int upHeading)
    {
        Vector2 up = Mathf.PosMod(upHeading / 90, 4) switch
        {
            0 => new Vector2(0f, 1f),
            1 => new Vector2(1f, 0f),
            2 => new Vector2(0f, -1f),
            _ => new Vector2(-1f, 0f)
        };
        return (up, new Vector2(-up.Y, up.X));
    }

    private static bool DropsTo(MapTerrain terrain, int cell, int x, int z)
    {
        if (!terrain.IsInside(x, z))
        {
            return false;
        }

        int neighbour = terrain.Index(x, z);
        return terrain.CellHeight(cell) - terrain.CellHeight(neighbour) > MapTerrain.MaxStepHeight;
    }
}
