using System;
using System.Collections.Generic;
using System.Linq;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.MapGeneration;

namespace NexusClash.Simulation.Tests.Shared;

/// <summary>Maps of the shipped worlds that a fill covers. A world whose land is open has none here.</summary>
internal static class FilledMaps
{
    public static readonly MatchDefinitions Definitions = ShippedDefinitions.Create();

    /// <param name="Mode">Null for the first Match mode.</param>
    /// <param name="IsUneven">True where the mass of the world is laid with an uneven outline, whether its own layout asks for one or not.</param>
    public sealed record Case(EnvironmentRecord World, DefinitionId Mode, string Preset, MapSettings Map, MatchFormat Format, int Seed, bool IsUneven = false)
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

        public override string ToString() => $"{World.Id}, {Mode}, {Preset} {Map.Width}x{Map.Depth} {Map.FillDensity}, {Format}, seed {Seed}{(IsUneven ? ", uneven" : "")}";
    }

    /// <summary>
    /// A world in a mode, in every Format, each with one Map preset per seed and another one with the next seed: four seeds bring every pair of Format and preset.
    /// What is laid on a Map depends on each of them, but a fault of one preset doesn't wait for one Format.
    /// </summary>
    public static Case[] InTurn(string mode, string world, int firstSeed, int seeds)
    {
        EnvironmentRecord environment = Definitions.EnvironmentOrDefault(new DefinitionId(world));
        DefinitionId played = new(mode);
        int turn = Definitions.Environments.ToList().IndexOf(environment);
        return
        [
            .. from i in Enumerable.Range(0, seeds)
               from format in Enum.GetValues<MatchFormat>()
               let preset = TestMapSettings.BuiltIn[(turn + (int)format + i) % TestMapSettings.BuiltIn.Length]
               select new Case(environment, played, preset.Name, environment.Fit(preset.Map, played), format, firstSeed + i),
        ];
    }

    /// <summary>One Map of a preset, such as one that a test once found at fault.</summary>
    public static Case On(string mode, string world, string preset, MatchFormat format, int seed)
    {
        EnvironmentRecord environment = Definitions.EnvironmentOrDefault(new DefinitionId(world));
        DefinitionId played = new(mode);
        return new Case(environment, played, preset, environment.Fit(TestMapSettings.BuiltIn.Single(each => each.Name == preset).Map, played), format, seed);
    }

    /// <summary>Two Maps of the Long Frost with few pines for their drifts: ponds took many of the drifts that the first one's share of pines is counted from, and the share of the second is smaller than the groups near its HQs.</summary>
    public static Case[] WithFewPines =>
    [
        Frost("short_economy", "Highlands", 192, FillDensity.Medium, 808738),
        Frost("long_combined", "Standard", 0, FillDensity.Light, 634520),
    ];

    private static Case Frost(string mode, string preset, int side, FillDensity density, int seed)
    {
        EnvironmentRecord world = Definitions.EnvironmentOrDefault(new DefinitionId("long_frost"));
        MapSettings map = TestMapSettings.BuiltIn.First(each => each.Item1 == preset).Item2;
        MapSettings sized = side == 0 ? map : map with { Width = side, Depth = side };
        return new Case(world, new DefinitionId(mode), preset, world.Fit(sized with { FillDensity = density }, new DefinitionId(mode)), MatchFormat.OneVsOne, seed);
    }

    /// <summary>The cases of <see cref="Sample"/> whose fill is one mass, in every Format, laid with an uneven outline.</summary>
    public static Case[] Uneven(int rounds)
    {
        MatchFormat[] formats = Enum.GetValues<MatchFormat>();
        Case[] masses = [.. Sample(rounds).Where(c => c.Played.Fills[0].IsMass)];
        return [.. masses.Select((c, i) =>
        {
            MatchFormat format = formats[i % formats.Length];
            bool isSmall = MatchFormats.SideCount(format) == 4 && Math.Min(c.Map.Width, c.Map.EffectiveDepth) < 104;
            return c with { World = WithUnevenMass(c.World), Map = isSmall ? c.Map with { Width = 112, Depth = 112 } : c.Map, Format = format, IsUneven = true };
        })];
    }

    private static EnvironmentRecord WithUnevenMass(EnvironmentRecord world) => world with
    {
        Fills = [.. world.Fills.Select(Uneven)],
        Modes = [.. world.Modes.Select(mode => mode with { Fills = [.. mode.Fills.Select(Uneven)] })],
    };

    private static FillRecord Uneven(FillRecord fill) => fill.IsMass && fill.Layout is { } layout ? fill with { Layout = layout with { LongestStraightSide = 8f, BayDepth = 5f } } : fill;

    /// <summary>Every world with a fill, Match mode and Map preset in turn with ever another Format, density, size and seed, so that a few cases hold some of everything.</summary>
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
                foreach (DefinitionId mode in Definitions.Modes.Select(mode => mode.Id).Where(mode => world.PlayedIn(mode).Fills.Count > 0))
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
}
