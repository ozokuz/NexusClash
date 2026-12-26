using System;
using System.Numerics;

namespace NexusClash.Simulation.Weather;

/// <summary>What somebody does with the next Storm at a machine for that (<see cref="Definitions.WeatherEngineRecord"/>). The number is the Value of the Order, so append only.</summary>
public enum WeatherLever
{
    /// <summary>The Omen begins at once.</summary>
    Now = 0,

    /// <summary>The Storm comes later.</summary>
    Back = 1,

    /// <summary>The Storm is stronger in one half of the Map.</summary>
    WorseNorth = 2,
    WorseSouth = 3,
    WorseEast = 4,
    WorseWest = 5,
}

/// <summary>Halves of the Map, cut through its middle: north is towards -Z. The Minimap of a player is turned to their side, so words for them come from there.</summary>
[Flags]
public enum MapHalves
{
    None = 0,
    North = 1,
    South = 2,
    East = 4,
    West = 8,
}

/// <summary>Which places lie in <see cref="MapHalves"/>.</summary>
public static class MapHalvesExtensions
{
    /// <summary>True when <paramref name="place"/> lies in one of these halves. The line in the middle is in none.</summary>
    public static bool Contain(this MapHalves halves, Vector3 place) =>
        ((halves & MapHalves.North) != 0 && place.Z < 0f) || ((halves & MapHalves.South) != 0 && place.Z > 0f)
        || ((halves & MapHalves.East) != 0 && place.X > 0f) || ((halves & MapHalves.West) != 0 && place.X < 0f);

    /// <summary>The half that <paramref name="lever"/> makes worse; none for another lever.</summary>
    public static MapHalves HalfOf(this WeatherLever lever) => lever switch
    {
        WeatherLever.WorseNorth => MapHalves.North,
        WeatherLever.WorseSouth => MapHalves.South,
        WeatherLever.WorseEast => MapHalves.East,
        WeatherLever.WorseWest => MapHalves.West,
        _ => MapHalves.None,
    };
}
