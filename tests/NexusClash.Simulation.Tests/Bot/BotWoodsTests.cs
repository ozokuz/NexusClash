using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using NexusClash.Simulation.Buildings;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Goods;
using NexusClash.Simulation.Matches;
using NexusClash.Simulation.Tests.Shared;
using NexusClash.Simulation.Tests.Shared.Scenarios;
using Xunit;

namespace NexusClash.Simulation.Tests.Bot;

/// <summary>What Bots do with the woods and rock fields that cover the land.</summary>
public sealed class BotWoodsTests
{
    private const int Width = 60;
    private const int Depth = 30;
    private static readonly Vector3 _home = new(-22f, 0f, 0f);
    private static readonly Vector3 _there = new(22f, 0f, 0f);
    private static readonly FillRecord _trees = FilledMaps.Definitions.Environments[0].Fills[0] with { SecondsToRemove = 6f };

    /// <summary>What only fills the way: nobody gathers there.</summary>
    private static readonly FillRecord _rocks = _trees with { Id = new DefinitionId("rocks"), Good = ShippedGoods.Ore, IsGathered = false, ReplacesClusters = false };

    /// <summary>A wall of rocks across the land, or round the only Crystal, is cut through. One gap in it is enough for nobody to touch it, and so is a wall nobody has seen yet.</summary>
    [Theory]
    [InlineData(Wall.BeforeTheEnemy, true)]
    [InlineData(Wall.BeforeTheEnemyWithAGap, false)]
    [InlineData(Wall.BeforeTheEnemyUnseen, false)]
    [InlineData(Wall.RoundTheOnlyCrystal, true)]
    public void ABotCutsAWayOnlyToWhatItKnowsItCannotReachOtherwise(Wall wall, bool isCut)
    {
        List<EntityId> rocks = [];
        ScenarioBuilder builder = Stage(wall != Wall.BeforeTheEnemyUnseen).WithStep(match =>
        {
            if (wall == Wall.RoundTheOnlyCrystal)
            {
                match.AddDeposit(ShippedGoods.Crystal, new Vector3(0.5f, 0f, 0.5f), 200);
                rocks.AddRange(Pieces(match, _rocks, -4.5f, -4.5f, 4, 4, except: at => at.X is > -4f and < 4f && at.Z is > -4f and < 4f));
            }
            else
            {
                rocks.AddRange(Pieces(match, _rocks, 1.5f, -13.5f, 2, 10, except: at => wall == Wall.BeforeTheEnemyWithAGap && at.Z is > 10f and < 13f));
            }
        });
        StagedMatch stage = builder.WithUnits(SideId.Cyan, TestMatches.Worker, 4).WithBot(SideId.Cyan).Build();
        bool wasCut = false;

        bool isThrough = stage.RunUntil(() =>
        {
            wasCut |= stage.Match.Units.Any(unit => stage.Match.HasClearErrand(unit.Id));
            return isCut && wasCut && !stage.Match.Units.Any(unit => stage.Match.HasClearErrand(unit.Id));
        }, wall == Wall.BeforeTheEnemyUnseen ? 6f : 60f);

        Assert.Equal(isCut, wasCut);
        Assert.Equal(isCut, isThrough);
        Assert.InRange(rocks.Count(id => stage.Match.GetDeposit(id).IsDepleted), isCut ? 1 : 0, isCut ? 3 : 0);
    }

    /// <summary>A few trees beside the HQ are nearer, but the wood behind them lasts.</summary>
    [Fact]
    public void AStationStandsWhereManyTreesAreInReach()
    {
        StagedMatch stage = Stage(seesAll: true).WithStep(match =>
        {
            Pieces(match, _trees, -22.5f, 10.5f, 1, 1);
            Pieces(match, _trees, -4.5f, -10.5f, 5, 7);
        }).WithUnits(SideId.Cyan, TestMatches.Worker, 4).WithBot(SideId.Cyan).Build();

        Assert.True(stage.RunUntil(() => Station(stage.Match) != null, 20f));
        Assert.InRange(stage.Match.Deposits.Count(tree => stage.Match.IsInStationReach(Station(stage.Match)!.Position, tree)), 10, 35);
    }

    /// <summary>The wood leaves no open ground round the HQ on which a Station fits, so its Workers clear some and build there.</summary>
    [Fact]
    public void AStationIsBuiltOnClearedGroundWhereNoneIsOpen()
    {
        StagedMatch stage = Stage(seesAll: true).WithStep(match =>
            Pieces(match, _trees, -28.5f, -13.5f, 12, 10, except: at => Vector3.Distance(at, _home) < 5f)).WithUnits(SideId.Cyan, TestMatches.Worker, 4).WithBot(SideId.Cyan).Build();
        int before = stage.Match.Deposits.Count(tree => !tree.IsDepleted);

        Assert.True(stage.RunUntil(() => Station(stage.Match) is { IsUnderConstruction: false }, 90f));
        Assert.InRange(stage.Match.Deposits.Count(tree => !tree.IsDepleted), before - 12, before - 1);
    }

    /// <summary>A site of its own deep in the wood is no dead end for a Bot: whom it sends there cuts the way.</summary>
    [Fact]
    public void ABotBuildsASiteDeepInTheWood()
    {
        StagedMatch stage = Stage(seesAll: true).WithStep(match =>
            Pieces(match, _trees, -28.5f, -13.5f, 12, 10, except: at => Vector3.Distance(at, _home) < 5f)).WithUnits(SideId.Cyan, TestMatches.Worker, 4).WithBot(SideId.Cyan).Build();
        Assert.True(TestMatches.Place(stage.Match, SideId.Cyan, TestMatches.RobotFactory, _home + new Vector3(13f, 0f, 0f)).Succeeded);
        BuildingState site = stage.Match.Buildings[^1];
        Assert.NotEmpty(site.Way);

        Assert.True(stage.RunUntil(() => !site.IsUnderConstruction, 180f));
        Assert.True(site.IsAlive);
    }

    public enum Wall
    {
        BeforeTheEnemy,
        BeforeTheEnemyWithAGap,
        BeforeTheEnemyUnseen,
        RoundTheOnlyCrystal,
    }

    private static BuildingState? Station(Match match) => match.Buildings.FirstOrDefault(building => building.Side == SideId.Cyan && building.Definition == TestMatches.Station);

    private static ScenarioBuilder Stage(bool seesAll)
    {
        ScenarioBuilder builder = ScenarioBuilder.OnGeneratedMap(7).OnFlatGround(Width, Depth)
            .WithChangedDefinitions(shipped => shipped.With(environments: [.. shipped.Environments.Select(world => world with { Fills = [_trees, _rocks], Modes = [], Storm = null })]))
            .WithStep(match =>
            {
                match.AddBuilding(SideId.Cyan, TestMatches.Hq, _home);
                match.AddBuilding(SideId.Orange, TestMatches.Hq, _there);
            })
            .WithGoods(SideId.Cyan, [new(ShippedGoods.Wood, 200), new(ShippedGoods.Ore, 100)]);
        return seesAll ? builder.WithoutFogOfWar() : builder;
    }

    /// <summary>Pieces side by side from the one with its middle at (<paramref name="x"/>, <paramref name="z"/>) on.</summary>
    private static List<EntityId> Pieces(Match match, FillRecord fill, float x, float z, int columns, int rows, System.Predicate<Vector3>? except = null) =>
        [.. from row in Enumerable.Range(0, rows)
            from column in Enumerable.Range(0, columns)
            let at = new Vector3(x + (3f * column), 0f, z + (3f * row))
            where except?.Invoke(at) != true
            select match.AddFill(fill.Id, at, FillDensity.Dense)];
}
