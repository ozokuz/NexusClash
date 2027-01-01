using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using NexusClash.Simulation.Buildings;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.MapGeneration;
using NexusClash.Simulation.Matches;
using NexusClash.Simulation.Navigation;
using NexusClash.Simulation.Tests.Shared;
using Xunit;

namespace NexusClash.Simulation.Tests.Economy;

/// <summary>The Maps of the shipped mode with a Market, whose many Deposits stand closer together than those of Short Combat, leave room for all it adds.</summary>
public sealed class ShippedEconomyMapTests
{
    private const int Seeds = 3;

    private static readonly MatchDefinitions _shipped = ShippedDefinitions.Create();
    private static readonly MatchModeRecord _mode = _shipped.Modes.Single(mode => mode.Economy != null);

    public static TheoryData<string, MatchFormat> WorldsAndFormats()
    {
        TheoryData<string, MatchFormat> all = [];
        foreach (EnvironmentRecord world in _shipped.Environments)
        {
            foreach (MatchFormat format in Enum.GetValues<MatchFormat>())
            {
                all.Add(world.Id.Value, format);
            }
        }

        return all;
    }

    [Theory]
    [MemberData(nameof(WorldsAndFormats))]
    public void TheExchangeTheLandingsAndAStakeForEachStationFitOnEveryMap(string worldId, MatchFormat format)
    {
        EnvironmentRecord world = _shipped.EnvironmentOrDefault(new DefinitionId(worldId));
        (string Preset, MapSettings Map, int Seed)[] cases =
        [
            .. from preset in TestMapSettings.BuiltIn
               from seed in Enumerable.Range(1, Seeds)
               select (preset.Name, world.Fit(preset.Map, _mode.Id), seed),
        ];

        ParallelWork.Run(cases, c =>
        {
            string name = $"{worldId}, {c.Preset}, {format}, seed {c.Seed}";
            Match match = Create(world.PlayedIn(_mode.Id), c.Map, format, c.Seed);

            Assert.NotNull(match.Exchange);
            Vector2 middle = new(match.Exchange.Position.X, match.Exchange.Position.Z);
            Assert.True(middle.Length() < match.BuildGrid.CellsX * BuildGrid.CellSize * 0.25f, $"{name}: the Exchange stands {middle.Length()} m from the middle.");
            LandingTests.AssertFair(match, name, least: 1, share: 0.55f);
            BuildingState[] hqs = [.. match.Buildings.Where(building => match.Definitions.GetBuilding(building.Definition).IsHq)];
            Assert.All(hqs.Skip(1), hq => Assert.True(match.Pathfinder.FindPath(hqs[0].Position, hq.Position).IsComplete, $"{name}: {hq.Side} can't be reached."));

            foreach (DefinitionId good in world.PlayedIn(_mode.Id).RawResources.Select(raw => raw.Good))
            {
                // A Station beside the Deposit, or what works right on top of it where nobody gathers it.
                BuildingRecord? station = match.Definitions.Buildings.FirstOrDefault(building => building.StationGood == good && CanPlace(building));
                BuildingRecord works = station ?? match.Definitions.Buildings.First(building => CanPlace(building) && match.Definitions.RecipesOf(building.Id).Any(recipe => recipe.OnDeposit == good));
                Assert.True(
                    match.Deposits.Where(deposit => deposit.Good == good).Any(deposit => (station != null ? Around(deposit.Position) : [deposit.Position])
                        .Any(at => match.CheckStake(SideId.Cyan, works.Id, match.BuildGrid.Near(works, at)).IsValid)),
                    $"{name}: no room for a {works.Id}.");
            }

            return true;

            bool CanPlace(BuildingRecord building) => match.FactionOf(SideId.Cyan).CanPlace(building.Id);
        });
    }

    private static IEnumerable<Vector3> Around(Vector3 deposit) =>
        from step in Enumerable.Range(0, 16)
        let angle = step * MathF.Tau / 16f
        select deposit + (4f * new Vector3(MathF.Cos(angle), 0f, MathF.Sin(angle)));

    private static Match Create(EnvironmentRecord world, MapSettings settings, MatchFormat format, int seed)
    {
        GeneratedMap map = MapGenerator.Generate(settings, seed, _mode.ApplyTo(world.ApplyTo(TestMapRules.Shipped())) with { Format = format }).Map!;
        return new Match(
            new MatchStartSettings(format, map.Seed) { Mode = _mode.Id, Environment = world.Id, Map = map, FogOfWar = false },
            _shipped.ReachableBy([], world.RawResources.Select(raw => raw.Good), _mode.Id, world),
            new DotRecastPathfinder(map.Terrain));
    }
}
