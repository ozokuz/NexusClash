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
    /// <summary>
    /// A Bot-only match of <paramref name="format"/> from <paramref name="seed"/>, with a runner holding a
    /// Bot per Side in Seat order; <paramref name="withAttackers"/> adds the test Striker and Wrecker definitions.
    /// The Sides play <paramref name="factions"/> in Seat order, the Clankers when none are given.
    /// Its recorder keeps a Keyframe every <paramref name="keyframeIntervalTicks"/>. With
    /// <paramref name="ownGround"/> its Map and navmesh are made afresh, for tests that two matches
    /// made apart play alike.
    /// </summary>
    public static MatchRunner Create(
        int seed,
        MatchFormat format = MatchFormat.OneVsOne,
        bool withAttackers = false,
        int keyframeIntervalTicks = Simulation.Replays.ReplayRecorder.DefaultKeyframeIntervalTicks,
        bool ownGround = false,
        params IReadOnlyList<DefinitionId> factions)
    {
        Match match = CreateMatch(seed, format, withAttackers, ownGround, factions);
        List<IOrderSource> bots = new();
        foreach (SideId side in MatchFormats.Sides(format))
        {
            bots.Add(new Simulation.Bot.MatchBot(side));
        }

        return new MatchRunner(match, bots, keyframeIntervalTicks: keyframeIntervalTicks);
    }

    /// <summary>The match alone, with its opening Workers, with no order sources.</summary>
    public static Match CreateMatch(int seed, MatchFormat format = MatchFormat.OneVsOne, bool withAttackers = false, bool ownGround = false, params IReadOnlyList<DefinitionId> factions)
    {
        MapGenerationRules rules = TestMapRules.Shipped() with { Format = format };
        MapSettings settings = format == MatchFormat.OneVsOne ? TestMapSettings.Default : TestMapSettings.Standard(MapShape.Square, 128, 128);
        GeneratedMap map = (ownGround ? MapGenerator.Generate(settings, seed, rules) : TestMaps.Generate(settings, seed, rules)).Map
            ?? throw new InvalidOperationException($"Seed {seed} made no {format} Map.");
        MatchStartSettings start = new(format, seed)
        {
            Map = map,
            Factions = factions,
            SidesKnowingEnemyHqs = MatchFormats.Sides(format),
        };
        MatchDefinitions definitions = ShippedDefinitions.For(factions);
        return new Match(start, withAttackers ? TestDamage.WithAttackers(definitions) : definitions, ownGround ? new DotRecastPathfinder(map.Terrain) : TestMaps.Pathfinder(map.Terrain));
    }
}
