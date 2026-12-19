using System;
using Godot;
using NexusClash.Simulation.MapGeneration;

namespace NexusClash.Match;

/// <summary>
/// Debug options for the generated Map, applied on top of Match setup's own Map controls each time
/// it opens: user command-line arguments after "--" override the Shape, size, Elevation levels,
/// Elevation coverage (percent raised) and seed, for example
/// <c>-- --map-shape=hourglass --map-width=96 --map-depth=144 --map-levels=2 --map-raised=30 --map-seed=1234</c>.
/// </summary>
public static class MapDebugOverrides
{
    public static MatchSettings Apply(MatchSettings settings)
    {
        return Apply(settings, OS.GetCmdlineUserArgs());
    }

    public static MatchSettings Apply(MatchSettings settings, string[] args)
    {
        ArgumentNullException.ThrowIfNull(settings);
        MapSettings map = settings.Map;
        int seed = settings.MapSeed;
        foreach (string arg in args)
        {
            string[] parts = arg.Split('=', 2);
            if (parts.Length != 2)
            {
                continue;
            }

            string value = parts[1];
            switch (parts[0])
            {
                case "--map-shape" when Enum.TryParse(value, ignoreCase: true, out MapShape shape):
                    map = map with { Shape = shape };
                    break;
                case "--map-width" when int.TryParse(value, out int width):
                    map = map with { Width = width };
                    break;
                case "--map-depth" when int.TryParse(value, out int depth):
                    map = map with { Depth = depth };
                    break;
                case "--map-levels" when int.TryParse(value, out int levels):
                    map = map with { ElevationLevels = levels };
                    break;
                case "--map-raised" when int.TryParse(value, out int coverage):
                    map = map with { ElevationCoverage = coverage };
                    break;
                case "--map-seed" when int.TryParse(value, out int parsedSeed):
                    seed = parsedSeed;
                    break;
            }
        }

        return settings with { Map = map, MapSeed = seed };
    }
}
