using System;
using System.Collections.Generic;
using System.Linq;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.MapGeneration;
using NexusClash.Simulation.Matches;
using NexusClash.Simulation.Navigation;

namespace NexusClash.Simulation.Tests.Shared;

/// <summary>Matches as the game builds them, from the shipped definitions on a Standard Map, for the tests and for the profiler.</summary>
internal static class StandardMatches
{
    /// <summary>
    /// A match of <paramref name="format"/> from <paramref name="seed"/>. With <paramref name="ownGround"/> its Map and navmesh are made afresh rather than
    /// shared with other matches; <paramref name="change"/> has the last word on its definitions.
    /// </summary>
    public static Match Create(
        int seed,
        MatchFormat format,
        IReadOnlyList<DefinitionId> factions,
        bool ownGround = false,
        DefinitionId? environment = null,
        MatchDefinitions? catalogue = null,
        DefinitionId? mode = null,
        Func<MatchDefinitions, MatchDefinitions>? change = null)
    {
        catalogue ??= ShippedDefinitions.Create();
        EnvironmentRecord world = catalogue.EnvironmentOrDefault(environment);
        DefinitionId played = catalogue.ModeOrDefault(mode).Id;
        MapGenerationRules rules = catalogue.ModeOrDefault(mode).ApplyTo(world.PlayedIn(played).ApplyTo(TestMapRules.Shipped())) with { Format = format };
        MapSettings settings = world.Fit(format == MatchFormat.OneVsOne ? TestMapSettings.Default : TestMapSettings.Standard(MapShape.Square, 128, 128), played);
        GeneratedMap map = (ownGround ? MapGenerator.Generate(settings, seed, rules) : TestMaps.Generate(settings, seed, rules)).Map
            ?? throw new InvalidOperationException($"Seed {seed} made no {format} Map.");
        MatchStartSettings start = new(format, seed)
        {
            Environment = environment,
            Mode = mode,
            EventSeed = mode == null ? 0 : seed,
            Map = map,
            Factions = [.. factions],
            SidesKnowingEnemyHqs = MatchFormats.Sides(format),
        };
        MatchDefinitions definitions = catalogue.ReachableBy(factions, rules.RawResources.Select(raw => raw.Good), played, world);
        return new Match(start, change == null ? definitions : change(definitions), ownGround ? new DotRecastPathfinder(map.Terrain) : TestMaps.Pathfinder(map.Terrain));
    }
}
