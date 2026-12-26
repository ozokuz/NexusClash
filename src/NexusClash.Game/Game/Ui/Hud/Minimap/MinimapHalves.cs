using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using NexusClash.Match;
using NexusClash.Player;
using NexusClash.Simulation.Weather;

namespace NexusClash.Ui.Hud.Minimap;

/// <summary>Halves of the Map as a player calls them: by where they lie on their own Minimap, which is turned to their side of the Map.</summary>
public static class MinimapHalves
{
    private static readonly WeatherLever[] _levers = [WeatherLever.WorseNorth, WeatherLever.WorseSouth, WeatherLever.WorseEast, WeatherLever.WorseWest];
    private static readonly string[] _names = ["upper", "lower", "left", "right"];

    /// <summary>The levers for each half, in the order upper, lower, left, right, with those words.</summary>
    public static IEnumerable<(WeatherLever Lever, string Name)> LeversFor(MatchController match) =>
        _levers.Select(lever => (lever, Name: NameOf(lever.HalfOf(), match))).OrderBy(each => Array.IndexOf(_names, each.Name));

    /// <summary>"upper half", or "upper and left halves".</summary>
    public static string NamesOf(MapHalves halves, MatchController match)
    {
        string[] names = [.. LeversFor(match).Where(each => halves.HasFlag(each.Lever.HalfOf())).Select(each => each.Name)];
        return names.Length == 1 ? $"{names[0]} half" : $"{string.Join(", ", names[..^1])} and {names[^1]} halves";
    }

    /// <summary>The part of a square from 0 to 1 with that half in it, as <see cref="MinimapTerrainShading.WorldToNormalized"/> has it: up is +Y.</summary>
    public static Rect2 PartOf(MapHalves half, int upHeading)
    {
        Vector3 towards = half switch
        {
            MapHalves.North => Vector3.Forward,
            MapHalves.South => Vector3.Back,
            MapHalves.East => Vector3.Right,
            _ => Vector3.Left,
        };
        Vector2 way = (MinimapTerrainShading.WorldToNormalized(towards, -Vector2.One, Vector2.One * 2f, upHeading) * 2f) - Vector2.One;
        return new Rect2(Mathf.Max(0f, way.X) * 0.5f, Mathf.Max(0f, way.Y) * 0.5f, 1f - (Mathf.Abs(way.X) * 0.5f), 1f - (Mathf.Abs(way.Y) * 0.5f));
    }

    private static string NameOf(MapHalves half, MatchController match)
    {
        Rect2 part = PartOf(half, MinimapTerrainShading.UpHeadingFor(StartHeading.ForLocalSide(match)));
        return part.Position.Y > 0f ? "upper" : part.Size.Y < 1f ? "lower" : part.Position.X > 0f ? "right" : "left";
    }
}
