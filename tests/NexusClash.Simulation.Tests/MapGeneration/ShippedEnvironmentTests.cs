using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using NexusClash.Simulation.Bot;
using NexusClash.Simulation.Buildings;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.MapGeneration;
using NexusClash.Simulation.Goods;
using NexusClash.Simulation.Matches;
using NexusClash.Simulation.Navigation;
using NexusClash.Simulation.Orders;
using NexusClash.Simulation.Runner;
using NexusClash.Simulation.Tests.Definitions;
using NexusClash.Simulation.Tests.Shared;

namespace NexusClash.Simulation.Tests.MapGeneration;

/// <summary>What every Environment the game ships has to be, those beside the Forest World above all: fair, and playable by every Faction.</summary>
public sealed class ShippedEnvironmentTests
{
    private static readonly MatchDefinitions _shipped = ShippedDefinitions.Create();

    /// <summary>The Environments besides the first, whose Maps <see cref="ShippedMapBaselineTests"/> pins.</summary>
    private static IEnumerable<EnvironmentRecord> Others => _shipped.Environments.Skip(1);

    /// <summary>Every Environment as each Match mode with Raw resources of its own plays it, and as the others do, without the one <see cref="ShippedMapBaselineTests"/> pins.</summary>
    private static (EnvironmentRecord World, DefinitionId Mode)[] Played =>
    [
        .. Others.Select(world => (world, _shipped.Modes[0].Id)),
        .. _shipped.Environments.SelectMany(world => world.Modes.Select(own => (world, own.Mode))),
    ];

    public static TheoryData<string> Factions => [.. _shipped.Factions.Select(faction => faction.Id.Value)];

    /// <summary>Every world and mode has every preset and every Format, but ever another half of their pairs.</summary>
    [Fact]
    public void EveryMapPresetGivesFairMapsInEveryFormat()
    {
        (EnvironmentRecord World, DefinitionId Mode, string Preset, MapSettings Map, MatchFormat Format, int Seed)[] cases =
        [
            .. from turn in Enumerable.Range(0, Played.Length)
               from at in Enumerable.Range(0, TestMapSettings.BuiltIn.Length)
               from format in Enum.GetValues<MatchFormat>()
               where (turn + at + (int)format) % 2 == 0
               let played = Played[turn]
               let preset = TestMapSettings.BuiltIn[at]
               select (played.World.PlayedIn(played.Mode), played.Mode, preset.Name, played.World.Fit(preset.Map, played.Mode), format, 1000),
        ];

        string[] problems = ParallelWork.Run(cases, c =>
        {
            MapGenerationResult result = Generate(c.World, c.Map, c.Format, c.Seed, _shipped.ModeOrDefault(c.Mode).GroundPerMoreSidePercent);
            string problem = result.Map is not GeneratedMap map ? result.FailureReason : string.Join(" ", UnfairOrMissing(c.World, map));
            return problem.Length == 0 ? "" : $"{c.World.Id}, {c.Mode}, {c.Preset}, {c.Format}, seed {c.Seed}: {problem}";
        });

        Assert.Equal([], problems.Where(problem => problem.Length > 0));
    }

    [Fact]
    public void ThinGroundGivesEachSideTheSameShareOfMoreDeposits()
    {
        (EnvironmentRecord World, DefinitionId Mode, MatchFormat Format)[] cases =
            [.. from played in Played from format in new[] { MatchFormat.OneVsOne, MatchFormat.FreeForAllThree } select (played.World, played.Mode, format)];
        string[] problems = ParallelWork.Run(cases, c =>
        {
            MatchModeRecord mode = _shipped.ModeOrDefault(c.Mode);
            MapSettings map = c.World.Fit(TestMapSettings.BuiltIn.First().Map with { Width = 128, Depth = 128 }, c.Mode);
            EnvironmentRecord thin = WorldModifiers.Apply(c.World, [new WorldModifier(WorldModifierKind.ThinGround)], mode, _shipped.Goods, [], 0);
            string name = $"{c.World.Id}, {c.Mode}, {c.Format}";
            if (Generate(c.World.PlayedIn(c.Mode), map, c.Format, 1000, mode.GroundPerMoreSidePercent).Map is not GeneratedMap usual)
            {
                return $"{name}: no usual Map";
            }

            MapGenerationResult result = Generate(thin, map, c.Format, 1000, mode.GroundPerMoreSidePercent);
            string unfair = result.Map is not GeneratedMap made ? result.FailureReason : string.Join(" ", UnfairOrMissing(thin, made));
            return unfair.Length > 0 ? $"{name}: {unfair}" : result.Map!.Clusters.Count > usual.Clusters.Count ? "" : $"{name}: {result.Map.Clusters.Count} Clusters, {usual.Clusters.Count} usually";
        });

        Assert.Equal([], problems.Where(problem => problem.Length > 0));
    }

    [Fact]
    public void OneVeinIsOneClusterAsFarFromEverySide()
    {
        (EnvironmentRecord World, DefinitionId Mode, DefinitionId Good, MatchFormat Format)[] cases =
        [
            .. from played in Played
               let vein = WorldModifiers.OfferedIn(played.World, _shipped.ModeOrDefault(played.Mode), _shipped.Goods, []).FirstOrDefault(modifier => modifier.Kind == WorldModifierKind.OneVein)
               where vein.Of is not null
               from format in new[] { MatchFormat.OneVsOne, MatchFormat.FreeForAllThree }
               select (played.World, played.Mode, vein.Of!.Value, format),
        ];
        Assert.NotEmpty(cases);
        string[] problems = ParallelWork.Run(cases, c =>
        {
            MatchModeRecord mode = _shipped.ModeOrDefault(c.Mode);
            EnvironmentRecord world = WorldModifiers.Apply(c.World, [new WorldModifier(WorldModifierKind.OneVein, c.Good)], mode, _shipped.Goods, [], 0);
            MapGenerationResult result = Generate(world, c.World.Fit(TestMapSettings.BuiltIn.First().Map with { Width = 128, Depth = 128 }, c.Mode), c.Format, 1000, mode.GroundPerMoreSidePercent);
            string name = $"{c.World.Id}, {c.Mode}, {c.Good}, {c.Format}";
            string unfair = result.Map is not GeneratedMap made ? result.FailureReason : string.Join(" ", UnfairOrMissing(world, made));
            int clusters = result.Map?.Clusters.Count(cluster => cluster.Good == c.Good) ?? 0;
            return unfair.Length > 0 ? $"{name}: {unfair}" : clusters == 1 ? "" : $"{name}: {clusters} Clusters";
        });

        Assert.Equal([], problems.Where(problem => problem.Length > 0));
    }

    [Fact]
    public void ABuildingFitsOnEveryDepositThatOneCanStandOn()
    {
        (EnvironmentRecord World, DefinitionId Mode, MapSettings Map, MatchFormat Format)[] cases =
        [
            .. from played in Played
               let world = played.World.PlayedIn(played.Mode)
               where world.RawResources.Any(raw => raw.SiteCells > 0)
               from preset in TestMapSettings.BuiltIn
               from format in new[] { MatchFormat.OneVsOne, MatchFormat.FreeForAllFour }
               select (world, played.Mode, played.World.Fit(preset.Map, played.Mode), format),
        ];

        int[] built = ParallelWork.Run(cases, c =>
        {
            GeneratedMap map = Generate(c.World, c.Map, c.Format, 4242).Map!;
            Match match = new(
                new MatchStartSettings(c.Format, map.Seed) { Mode = c.Mode, Environment = c.World.Id, Map = map, FogOfWar = false },
                _shipped.ReachableBy([], c.World.RawResources.Select(raw => raw.Good), c.Mode, c.World), new DotRecastPathfinder(map.Terrain));
            TestMatches.SetGoods(match, SideId.Cyan, GoodAmounts.Create([.. match.Definitions.Goods.Select(good => new GoodAmount(good.Id, 5000))]));
            // Two buildings may work the same Deposit, so none is placed for good. A pit goes only where a Deposit is used up, and none is yet.
            (DefinitionId Building, Vector3 At)[] sites =
            [
                .. from deposit in match.Deposits
                   from recipe in match.Definitions.Recipes
                   where recipe.OnDeposit == deposit.Good && match.Definitions.GetBuilding(recipe.Factory).KnowHow?.Pit == null && match.FactionOf(SideId.Cyan).CanPlace(recipe.Factory)
                   select (recipe.Factory, deposit.Position),
            ];
            foreach ((DefinitionId building, Vector3 at) in sites)
            {
                // Where ground needs a Claim, what stands there begins as a stake.
                PlacementRejection rejection = match.Mode.Economy?.Land != null
                    ? match.CheckStake(SideId.Cyan, building, match.BuildGrid.Near(match.Definitions.GetBuilding(building), at)).Rejection
                    : match.CheckPlacement(SideId.Cyan, building, at).Rejection;
                Assert.True(rejection == PlacementRejection.None, $"{building} at {at}: {rejection}");
            }

            return sites.Length;
        });

        Assert.All(built, count => Assert.True(count > 0));
    }

    /// <summary>Its Bot shows it: what it can pay for from the Starting resources and the Clusters near its HQ leads to a Unit that fights.
    /// It adds no Housing to spare, so that this asks what the ground gives and not how a Bot spends its opening there. <see cref="ProductionWebTests"/> has the quick half of it: that all it needs for one can be had.</summary>
    [Theory]
    [Trait("Category", "Soak")]
    [MemberData(nameof(Factions))]
    public void EveryFactionGetsItsFirstFighter(string faction)
    {
        const float maxSeconds = 300f;
        MatchDefinitions catalogue = DefinitionOverrides.With(_shipped, [$"factions.{faction}.BotPlan.SpareHousing=0"]);
        foreach (EnvironmentRecord world in Others)
        {
            DefinitionId id = new(faction);
            MatchRunner runner = BotMatches.Create(4242, environment: world.Id, catalogue: catalogue, factions: [id, id]);
            Match match = runner.Match;
            bool HasFighter(SideId side) => match.Units.Any(unit => unit.Side == side && unit.IsAlive && unit.PicksTargets);
            while (match.Tick < maxSeconds * TickRate.TicksPerSecond && !(HasFighter(SideId.Cyan) && HasFighter(SideId.Orange)))
            {
                runner.Step();
            }

            TestContext.Current.TestOutputHelper?.WriteLine($"{faction} in {world.Id}: {match.Tick * TickRate.TickSeconds} s");
            Assert.True(HasFighter(SideId.Cyan) && HasFighter(SideId.Orange), $"The {faction} have no fighter in {world.Id} after {maxSeconds} s.");
        }
    }

    private static MapGenerationResult Generate(EnvironmentRecord world, MapSettings map, MatchFormat format, int seed, int groundPerMoreSide = 0) =>
        MapGenerator.Generate(map, seed, world.ApplyTo(TestMapRules.Shipped()) with { Format = format, GroundPerMoreSidePercent = groundPerMoreSide });

    /// <summary>The Raw resources that are missing on <paramref name="map"/>, or much nearer to one Side than to another. Of those a fill takes the place of, <see cref="FillPlacementTests"/> asks the same.</summary>
    private static IEnumerable<string> UnfairOrMissing(EnvironmentRecord world, GeneratedMap map)
    {
        foreach (RawResourceRules raw in world.RawResources.Where(raw => !world.IsReplaced(raw.Good)))
        {
            float[] nearest = [.. map.Fairness!.Sides.Select(side => side.NearestDeposits.Single(deposit => deposit.Good == raw.Good).Distance)];
            if (!(nearest.Max() - nearest.Min() <= TestMapRules.Shipped().NearestGoodTolerance))
            {
                yield return $"{raw.Good} at {string.Join(", ", nearest)} m.";
            }
        }
    }
}
