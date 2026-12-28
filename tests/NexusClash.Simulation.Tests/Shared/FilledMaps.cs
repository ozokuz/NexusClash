using System;
using System.Collections.Generic;
using System.Linq;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.MapGeneration;

namespace NexusClash.Simulation.Tests.Shared;

/// <summary>Maps of the shipped worlds with the fills that are ready for them.</summary>
internal static class FilledMaps
{
    public static readonly MatchDefinitions Definitions = WithFills();

    /// <param name="Mode">Null for the first Match mode.</param>
    public sealed record Case(EnvironmentRecord World, DefinitionId Mode, string Preset, MapSettings Map, MatchFormat Format, int Seed)
    {
        public EnvironmentRecord Played => World.PlayedIn(Mode);

        public MapGenerationRules Rules => Definitions.ModeOrDefault(Mode).ApplyTo(Played.ApplyTo(TestMapRules.Shipped())) with { Format = Format };

        public MapGenerationResult Generate() => MapGenerator.Generate(Map, Seed, Rules);

        /// <summary>The Map, made once for all tests. Without one <paramref name="problem"/> says why, and is empty where the settings and seed make none without a fill either.</summary>
        public GeneratedMap? Make(out string problem)
        {
            MapGenerationResult result = TestMaps.Generate(Map, Seed, Rules);
            bool isOwnFault = result.Map == null && MapGenerator.Generate(Map, Seed, Rules with { Fill = null, RawResources = Played.RawResources }).Succeeded;
            problem = isOwnFault ? $"{this}: {result.FailureReason}" : "";
            return result.Map;
        }

        public override string ToString() => $"{World.Id}, {Mode}, {Preset} {Map.Width}x{Map.Depth} {Map.FillDensity}, {Format}, seed {Seed}";
    }

    /// <summary>Every world, Match mode and Map preset in turn with ever another Format, density, size and seed, so that a few cases hold some of everything.</summary>
    /// <param name="rounds">How often each world, mode and preset comes.</param>
    public static Case[] Sample(int rounds, int firstSeed = 1000)
    {
        MatchFormat[] formats = Enum.GetValues<MatchFormat>();
        int[] sides = [0, 0, 128, 144, 192];
        List<Case> cases = [];
        for (int round = 0; round < rounds; round++)
        {
            foreach (EnvironmentRecord world in Definitions.Environments)
            {
                foreach (DefinitionId mode in Definitions.Modes.Select(mode => mode.Id))
                {
                    foreach ((string preset, MapSettings map) in TestMapSettings.BuiltIn)
                    {
                        int at = cases.Count + round;
                        int side = sides[at % sides.Length];
                        MatchFormat format = formats[at / 2 % formats.Length];
                        MapSettings sized = side == 0 ? map : map with { Width = side, Depth = side };
                        if (MatchFormats.SideCount(format) == 4 && Math.Min(sized.Width, sized.EffectiveDepth) < 104)
                        {
                            sized = sized with { Width = 112, Depth = 112 };
                        }

                        cases.Add(new Case(world, mode, preset, world.Fit(sized with { FillDensity = (FillDensity)(at / 3 % 3) }, mode), format, firstSeed + (cases.Count * 7919)));
                    }
                }
            }
        }

        return [.. cases];
    }

    /// <summary>The whole catalogue with every fill listed that is ready but not in the shipped worlds yet (docs/environments.md).</summary>
    private static MatchDefinitions WithFills()
    {
        MatchDefinitions shipped = ShippedDefinitions.Create();
        return shipped.With(environments: [.. shipped.Environments.Select(world => world with
        {
            Fills = [.. In(world.Id, null), .. world.Fills],
            Modes = [.. world.Modes.Select(mode => mode with { Fills = [.. In(world.Id, mode.Mode), .. mode.Fills] })],
        })]);

        static ValueList<FillRecord> In(DefinitionId world, DefinitionId? mode) =>
            [.. ShippedData.Rules.UnlistedFills.Where(fill => fill.Environment == world && fill.Mode == mode).Select(fill => fill.Fill)];
    }
}
