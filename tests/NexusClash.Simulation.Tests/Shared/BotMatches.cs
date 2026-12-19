using System;
using System.Collections.Generic;
using System.Numerics;
using NexusClash.Simulation.Buildings;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.MapGeneration;
using NexusClash.Simulation.Matches;
using NexusClash.Simulation.Navigation;
using NexusClash.Simulation.Orders;
using NexusClash.Simulation.Runner;

namespace NexusClash.Simulation.Tests.Shared;

/// <summary>
/// Matches with a Bot in every Seat, as the game builds them: the shipped definitions on a Standard
/// Map generated from a seed, Fog of war on, every Bot knowing the enemy starting HQs, and the
/// opening Workers spawned round each HQ, facing the first enemy HQ.
/// </summary>
internal static class BotMatches
{
    private static readonly DefinitionId _worker = new("worker");

    /// <summary>A Bot-only match of <paramref name="format"/> from <paramref name="seed"/>, with a runner holding a Bot per Side in Seat order.</summary>
    public static MatchRunner Create(int seed, MatchFormat format = MatchFormat.OneVsOne)
    {
        Match match = CreateMatch(seed, format);
        List<IOrderSource> bots = new();
        foreach (SideId side in MatchFormats.Sides(format))
        {
            bots.Add(new Simulation.Bot.MatchBot(side));
        }

        return new MatchRunner(match, bots);
    }

    /// <summary>The match alone, opening Workers spawned, with no order sources.</summary>
    public static Match CreateMatch(int seed, MatchFormat format = MatchFormat.OneVsOne)
    {
        MapGenerationRules rules = TestMapRules.Shipped() with { Format = format };
        MapSettings settings = format == MatchFormat.OneVsOne ? TestMapSettings.Default : TestMapSettings.Standard(MapShape.Square, 128, 128);
        GeneratedMap map = MapGenerator.Generate(settings, seed, rules).Map
            ?? throw new InvalidOperationException($"Seed {seed} made no {format} Map.");
        MatchStartSettings start = new(format, seed)
        {
            Map = map,
            SidesKnowingEnemyHqs = MatchFormats.Sides(format),
        };
        Match match = new(start, ShippedDefinitions.Create(), new DotRecastPathfinder(map.Terrain));
        foreach (SideId side in MatchFormats.Sides(format))
        {
            SpawnOpeningWorkers(match, side);
        }

        return match;
    }

    /// <summary>The game's opening Workers: on an arc round the HQ, facing the first enemy's HQ.</summary>
    private static void SpawnOpeningWorkers(Match match, SideId side)
    {
        int count = match.Definitions.Rules.StartingWorkers;
        BuildingState hq = match.GetBuilding(match.StartingHqOf(side));
        BuildingState enemyHq = match.GetBuilding(match.StartingHqOf(MatchFormats.EnemiesOf(match.Settings.Format, side)[0]));
        Vector3 toEnemy = enemyHq.Position - hq.Position;
        toEnemy.Y = 0f;
        Vector3 forward = toEnemy.LengthSquared() > 0.01f ? Vector3.Normalize(toEnemy) : new Vector3(0f, 0f, -1f);
        float baseAngle = MathF.Atan2(forward.Z, forward.X);
        float yaw = MathF.Atan2(forward.X, forward.Z);
        float spawnRadius = (MathF.Max(hq.Footprint.X, hq.Footprint.Y) * 0.5f) + 2.5f;
        for (int i = 0; i < count; i++)
        {
            float t = count > 1 ? (i / (float)(count - 1)) - 0.5f : 0f;
            float angle = baseAngle + (t * MathF.PI * 0.75f);
            Vector3 position = hq.Position + new Vector3(MathF.Cos(angle) * spawnRadius, 0f, MathF.Sin(angle) * spawnRadius);
            match.SpawnRobot(side, _worker, match.TrySampleNavMesh(position, 3f, out Vector3 sampled) ? sampled : position, yaw);
        }
    }
}
