using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Numerics;
using System.Security.Cryptography;
using System.Text;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.MapGeneration;
using NexusClash.Simulation.Tests.Shared;

namespace NexusClash.Simulation.Tests.MapGeneration;

/// <summary>
/// Pins the Maps the built-in Map presets generate in every Format in open country, and some of the forest in every Match mode and density, as digests of the terrain, HQs,
/// Obstacles, Clusters and trees in <c>ShippedMapBaseline.txt</c>. A generator change that keeps
/// <see cref="MapGenerator.Version"/> must leave the file unchanged; one that bumps it records a new
/// file by running this test with NEXUSCLASH_UPDATE_SHIPPED_MAPS=1.
/// </summary>
public sealed class ShippedMapBaselineTests
{
    private const string UpdateVariable = "NEXUSCLASH_UPDATE_SHIPPED_MAPS";
    private const int SeedsPerPreset = 6;

    [Fact]
    public void TheBuiltInMapPresetsGenerateTheirBaselineMaps()
    {
        List<(string Name, MapSettings Map, MapGenerationRules Rules, int Seed)> cases =
        [
            .. from preset in TestMapSettings.BuiltIn
               from format in Enum.GetValues<MatchFormat>()
               from seed in Enumerable.Range(0, SeedsPerPreset)
               select (preset.Name, preset.Map, OpenCountry.MapRules with { Format = format }, 1000 + (seed * 7919)),
            .. InTheForest(),
        ];
        string[] lines = ParallelWork.Run(cases, c =>
        {
            MapGenerationResult result = MapGenerator.Generate(c.Map, c.Seed, c.Rules);
            return $"{c.Name}, {c.Rules.Format}, seed {c.Seed}: {(result.Map is GeneratedMap map ? Digest(map) : result.FailureReason)}";
        });

        if (Environment.GetEnvironmentVariable(UpdateVariable) == "1")
        {
            File.WriteAllLines(BaselinePath, lines);
            Assert.Skip("Recorded the shipped Maps instead of checking them.");
        }

        Assert.Equal(File.ReadAllLines(BaselinePath), lines);
    }

    /// <summary>Two Maps for each Match mode and density of the forest, one for two Sides and one for four.</summary>
    private static IEnumerable<(string Name, MapSettings Map, MapGenerationRules Rules, int Seed)> InTheForest()
    {
        MatchDefinitions shipped = ShippedDefinitions.Create();
        EnvironmentRecord forest = shipped.Environments[0];
        return from mode in shipped.Modes
               from density in Enum.GetValues<FillDensity>()
               from format in (MatchFormat[])[MatchFormat.OneVsOne, MatchFormat.FreeForAllFour]
               let side = mode.Id == shipped.Modes[0].Id && format == MatchFormat.OneVsOne ? 96 : 128
               select ($"{mode.Id}, {density} woods", forest.Fit(TestMapSettings.Standard(MapShape.Square, side, side) with { FillDensity = density }, mode.Id),
                   mode.ApplyTo(forest.PlayedIn(mode.Id).ApplyTo(TestMapRules.Shipped())) with { Format = format }, 309841);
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

        foreach (Vector3 piece in map.Fill?.Pieces ?? [])
        {
            Add(piece);
        }

        string digest = Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(text.ToString())))[..16];
        return $"try {map.Attempt + 1}, {map.Clusters.Count} Clusters, {digest}, fingerprint {map.Fingerprint}";
    }

    private static string GoodOf(GeneratedCluster cluster) => cluster.Good.Value;
}
