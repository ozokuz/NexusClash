using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using System.Runtime.CompilerServices;
using Godot;
using NexusClash.Match;
using NexusClash.Simulation.MapGeneration;
using NexusClash.Simulation.Navigation;
using NexusClash.World;

namespace NexusClash.Tests.Shared;

/// <summary>
/// Test-project autoload that gives Controls the game's Theme and installs the per-process Map and
/// base navmesh caches for Godot tests. Godot applies <c>gui/theme/custom</c> only at engine start,
/// before gdUnit4 mounts the game, so the test runtime has no project theme. The buses of the game's sounds are the same case.
/// </summary>
public sealed partial class GameThemeInstaller : Node
{
    private static readonly Dictionary<(MapSettings Settings, int Seed, MapGenerationRules Rules), MapGenerationResult> _mapCache =
        new(MapCacheKeyComparer.Instance);
    private static readonly ConditionalWeakTable<MapTerrain, DotRecastPathfinder> _pathfinderCache = new();

    public override void _EnterTree()
    {
        InstallTestCaches();
        AudioServer.SetBusLayout(GD.Load<AudioBusLayout>(GameProjectSettings.Get("audio/buses/default_bus_layout").AsString()));

        Theme gameTheme = GameProjectSettings.LoadTheme();
        Theme defaultTheme = ThemeDB.GetDefaultTheme();
        defaultTheme.MergeWith(gameTheme);
        if (gameTheme.HasDefaultFont())
        {
            defaultTheme.DefaultFont = gameTheme.DefaultFont;
        }

        if (gameTheme.HasDefaultFontSize())
        {
            defaultTheme.DefaultFontSize = gameTheme.DefaultFontSize;
        }

        if (gameTheme.HasDefaultBaseScale())
        {
            defaultTheme.DefaultBaseScale = gameTheme.DefaultBaseScale;
        }
    }

    private static void InstallTestCaches()
    {
        ArenaBuilder.MapGeneratorOverride = static (settings, seed, rules) =>
        {
            (MapSettings, int, MapGenerationRules) key = (settings, seed, rules);
            if (!_mapCache.TryGetValue(key, out MapGenerationResult? cached))
            {
                cached = MapGenerator.Generate(settings, seed, rules);
                _mapCache[key] = cached;
            }

            return cached;
        };

        MatchController.PathfinderFactoryOverride = static terrain =>
        {
            DotRecastPathfinder basePathfinder = _pathfinderCache.GetValue(terrain, static t => new DotRecastPathfinder(t));
            return basePathfinder.Clone();
        };
    }

    /// <summary>Compares <see cref="MapGenerationRules"/> by value, including its <see cref="MapGenerationRules.ObstacleShapes"/> list.</summary>
    private sealed class MapCacheKeyComparer : IEqualityComparer<(MapSettings Settings, int Seed, MapGenerationRules Rules)>
    {
        private static readonly IReadOnlyList<System.Numerics.Vector3> _placeholderShapes = [];

        public static readonly MapCacheKeyComparer Instance = new();

        public bool Equals((MapSettings Settings, int Seed, MapGenerationRules Rules) x, (MapSettings Settings, int Seed, MapGenerationRules Rules) y) =>
            x.Seed == y.Seed
            && x.Settings.Equals(y.Settings)
            && (x.Rules with { ObstacleShapes = _placeholderShapes }).Equals(y.Rules with { ObstacleShapes = _placeholderShapes })
            && x.Rules.ObstacleShapes.SequenceEqual(y.Rules.ObstacleShapes);

        public int GetHashCode((MapSettings Settings, int Seed, MapGenerationRules Rules) obj)
        {
            HashCode hash = new();
            hash.Add(obj.Settings);
            hash.Add(obj.Seed);
            hash.Add(obj.Rules with { ObstacleShapes = _placeholderShapes });
            foreach (System.Numerics.Vector3 shape in obj.Rules.ObstacleShapes)
            {
                hash.Add(shape);
            }

            return hash.ToHashCode();
        }
    }
}
