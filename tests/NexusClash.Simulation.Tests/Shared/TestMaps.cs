using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using System.Runtime.CompilerServices;
using NexusClash.Simulation.MapGeneration;
using NexusClash.Simulation.Navigation;

namespace NexusClash.Simulation.Tests.Shared;

/// <summary>
/// Generated Maps and navmeshes for tests that only need one to play on. Generating a Map and
/// voxelising its ground cost far more than most such tests do, and many ask for the same ones, so
/// each is made once and shared: a Map is never written to after it is generated, and every match
/// gets its own <see cref="DotRecastPathfinder.Clone"/>. Tests of the generator or of the navmesh
/// itself call <see cref="MapGenerator"/> and the <see cref="DotRecastPathfinder"/> constructor.
/// </summary>
internal static class TestMaps
{
    private static readonly ConcurrentDictionary<(MapSettings Settings, int Seed, MapGenerationRules Rules), Lazy<MapGenerationResult>> _maps = new(new MapKeyComparer());
    private static readonly ConcurrentDictionary<(int Width, int Depth), Lazy<DotRecastPathfinder>> _flat = new();
    private static readonly ConditionalWeakTable<MapTerrain, Lazy<DotRecastPathfinder>> _onTerrain = new();

    /// <summary>What <see cref="MapGenerator.Generate"/> gives for the same arguments.</summary>
    public static MapGenerationResult Generate(MapSettings settings, int seed, MapGenerationRules rules) =>
        _maps.GetOrAdd((settings, seed, rules), static key => new(() => MapGenerator.Generate(key.Settings, key.Seed, key.Rules))).Value;

    /// <summary>A pathfinder of its own on <paramref name="terrain"/>, which must not change from here on.</summary>
    public static DotRecastPathfinder Pathfinder(MapTerrain terrain) =>
        _onTerrain.GetValue(terrain, static ground => new(() => new DotRecastPathfinder(ground))).Value.Clone();

    /// <summary>A pathfinder of its own on flat, open ground of <paramref name="width"/> by <paramref name="depth"/> cells.</summary>
    public static DotRecastPathfinder FlatPathfinder(int width, int depth) =>
        _flat.GetOrAdd((width, depth), static size => new(() => new DotRecastPathfinder(MapTerrain.CreateFlat(size.Width, size.Depth)))).Value.Clone();

    /// <summary>Compares the rules by value, their list of Obstacle shapes included.</summary>
    private sealed class MapKeyComparer : IEqualityComparer<(MapSettings Settings, int Seed, MapGenerationRules Rules)>
    {
        private static readonly IReadOnlyList<Vector3> _noShapes = [];

        public bool Equals((MapSettings Settings, int Seed, MapGenerationRules Rules) x, (MapSettings Settings, int Seed, MapGenerationRules Rules) y) =>
            x.Seed == y.Seed
            && x.Settings.Equals(y.Settings)
            && WithoutShapes(x.Rules).Equals(WithoutShapes(y.Rules))
            && x.Rules.ObstacleShapes.SequenceEqual(y.Rules.ObstacleShapes);

        public int GetHashCode((MapSettings Settings, int Seed, MapGenerationRules Rules) key) =>
            HashCode.Combine(key.Settings, key.Seed, WithoutShapes(key.Rules));

        private static MapGenerationRules WithoutShapes(MapGenerationRules rules) => rules with { ObstacleShapes = _noShapes };
    }
}
