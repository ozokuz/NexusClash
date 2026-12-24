using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Numerics;
using System.Security.Cryptography;
using System.Text;
using NexusClash.Simulation.MapGeneration;
using NexusClash.Simulation.Tests.Shared;

namespace NexusClash.Simulation.Tests.MapGeneration;

/// <summary>
/// Pins the Maps the built-in Map presets generate in every Format, as digests of the terrain, HQs,
/// Obstacles and Clusters in <c>ShippedMapBaseline.txt</c>. A generator change that keeps
/// <see cref="MapGenerator.Version"/> must leave the file unchanged; one that bumps it records a new
/// file by running this test with NEXUSCLASH_UPDATE_SHIPPED_MAPS=1.
/// </summary>
public sealed class ShippedMapBaselineTests
{
    private const string UpdateVariable = "NEXUSCLASH_UPDATE_SHIPPED_MAPS";
    private const int SeedsPerPreset = 6;

    private static readonly (string Name, MapSettings Map)[] _presets =
    [
        ("Standard", TestMapSettings.Default),
        ("Open field", TestMapSettings.Standard(MapShape.Rectangle, 128, 96) with { WoodClusters = 14, OreClusters = 14, ClusterSpread = 0.6f }),
        ("Highlands", TestMapSettings.Standard(MapShape.Square, 112, 112) with { ElevationLevels = 2, ElevationCoverage = 40, ObstacleDensity = 15, CrystalPrefersHighGround = true }),
        ("Maze", TestMapSettings.Standard(MapShape.Square, 112, 112) with { ObstacleDensity = 70, ObstacleBias = 80 }),
    ];

    [Fact]
    public void TheBuiltInMapPresetsGenerateTheirBaselineMaps()
    {
        List<(string Name, MapSettings Map, MatchFormat Format, int Seed)> cases =
        [
            .. from preset in _presets
               from format in Enum.GetValues<MatchFormat>()
               from seed in Enumerable.Range(0, SeedsPerPreset)
               select (preset.Name, preset.Map, format, 1000 + (seed * 7919)),
        ];
        string[] lines = ParallelWork.Run(cases, c =>
        {
            MapGenerationResult result = MapGenerator.Generate(c.Map, c.Seed, TestMapRules.Shipped() with { Format = c.Format });
            return $"{c.Name}, {c.Format}, seed {c.Seed}: {(result.Map is GeneratedMap map ? Digest(map) : result.FailureReason)}";
        });

        if (Environment.GetEnvironmentVariable(UpdateVariable) == "1")
        {
            File.WriteAllLines(BaselinePath, lines);
            Assert.Skip("Recorded the shipped Maps instead of checking them.");
        }

        Assert.Equal(File.ReadAllLines(BaselinePath), lines);
    }

    private static string BaselinePath
    {
        get
        {
            for (DirectoryInfo? folder = new(AppContext.BaseDirectory); folder != null; folder = folder.Parent)
            {
                if (File.Exists(Path.Combine(folder.FullName, "NexusClash.Simulation.Tests.csproj")))
                {
                    return Path.Combine(folder.FullName, "MapGeneration", "ShippedMapBaseline.txt");
                }
            }

            throw new DirectoryNotFoundException($"The test project's folder is not above {AppContext.BaseDirectory}.");
        }
    }

    private static string Digest(GeneratedMap map)
    {
        StringBuilder text = new();
        void Add(Vector3 point) => text.Append(CultureInfo.InvariantCulture, $"{point.X:R},{point.Y:R},{point.Z:R};");

        MapTerrain terrain = map.Terrain;
        text.Append(CultureInfo.InvariantCulture, $"{map.Attempt} {terrain.CellsX}x{terrain.CellsZ}:");
        for (int i = 0; i < terrain.CellCount; i++)
        {
            text.Append(terrain.IsInside(i) ? '1' : '0').Append(terrain.IsBlocked(i) ? '1' : '0').Append(terrain.LevelAt(i));
        }

        foreach (MapRamp ramp in terrain.Ramps)
        {
            text.Append(ramp);
        }

        foreach (GeneratedObstacle obstacle in map.Obstacles)
        {
            Add(obstacle.GroundCenter);
            Add(obstacle.Size);
        }

        Add(map.PlayerHq);
        Add(map.OrangeHq);
        foreach (Vector3 hq in map.ExtraHqs)
        {
            Add(hq);
        }

        foreach (GeneratedCluster cluster in map.Clusters)
        {
            text.Append(CultureInfo.InvariantCulture, $"{GoodOf(cluster)} {cluster.Role} {cluster.Side}:");
            foreach (Vector3 deposit in cluster.Deposits)
            {
                Add(deposit);
            }
        }

        string digest = Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(text.ToString())))[..16];
        return $"try {map.Attempt + 1}, {map.Clusters.Count} Clusters, {digest}, fingerprint {map.Fingerprint}";
    }

    private static string GoodOf(GeneratedCluster cluster) => cluster.Type.ToGoodId().Value;
}
