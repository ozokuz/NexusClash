using System.Linq;
using System.Numerics;
using NexusClash.Simulation.Buildings;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Matches;
using NexusClash.Simulation.Orders;
using NexusClash.Simulation.Tests.Shared;
using NexusClash.Simulation.Views;
using Xunit;

namespace NexusClash.Simulation.Tests.Buildings;

/// <summary>What a building gets for each finished building of its Side it touches, and what the placement preview says of it.</summary>
public sealed class NeighbourTests
{
    /// <summary>The Press stands on cells 10 to 12 both ways; a School covers 4 by 2 cells before any turn.</summary>
    [Theory]
    [InlineData("test_kiln", 13, 10, BuildRotation.Deg0, true)]
    [InlineData("test_kiln", 13, 12, BuildRotation.Deg0, true)]
    [InlineData("test_kiln", 13, 13, BuildRotation.Deg0, false)]
    [InlineData("test_kiln", 7, 7, BuildRotation.Deg0, false)]
    [InlineData("test_kiln", 14, 10, BuildRotation.Deg0, false)]
    [InlineData("test_school", 8, 7, BuildRotation.Deg0, false)]
    [InlineData("test_school", 8, 7, BuildRotation.Deg90, true)]
    [InlineData("test_school", 8, 7, BuildRotation.Deg270, true)]
    [InlineData("test_school", 8, 6, BuildRotation.Deg90, false)]
    public void OnlyASharedEdgeMakesANeighbour(string other, int x, int z, BuildRotation rotation, bool touches)
    {
        Match match = TestKeepers.OnFlatGround();
        EntityId press = TestKeepers.Put(match, TestKeepers.Press, 10, 10);
        EntityId second = TestKeepers.Put(match, new DefinitionId(other), x, z, rotation);

        int expected = touches ? 1 : 0;
        Assert.Equal(expected, TestKeepers.BonusOf(match, press)!.Value.Count);
        Assert.Equal(expected, TestKeepers.BonusOf(match, second)!.Value.Count);
    }

    [Fact]
    public void AFittingPairCountsDoubleForBoth()
    {
        Match match = TestKeepers.OnFlatGround();
        EntityId press = TestKeepers.Put(match, TestKeepers.Press, 10, 10);
        EntityId post = TestKeepers.Put(match, TestKeepers.Post, 13, 10);
        EntityId kiln = TestKeepers.Put(match, TestKeepers.Kiln, 10, 13);

        Assert.Equal(new NeighbourBonus(false, 0.24f, 2, 1), TestKeepers.BonusOf(match, press));
        Assert.Equal(new NeighbourBonus(true, 0.16f, 1, 1), TestKeepers.BonusOf(match, post));
        Assert.Equal(new NeighbourBonus(true, 0.08f, 1, 0), TestKeepers.BonusOf(match, kiln));
    }

    [Fact]
    public void SixCountAtMostAndThoseThatFitFirst()
    {
        Match match = TestKeepers.OnFlatGround();
        EntityId hall = TestKeepers.Put(match, TestKeepers.Hall, 20, 20);
        foreach ((int x, int z) in new[] { (18, 20), (18, 22), (24, 20), (24, 22), (20, 18), (22, 18) })
        {
            TestKeepers.Put(match, TestKeepers.Post, x, z);
        }

        Assert.Equal(0.48f, TestKeepers.BonusOf(match, hall)!.Value.Share, 4);
        TestKeepers.Put(match, TestKeepers.School, 20, 24);

        NeighbourBonus bonus = TestKeepers.BonusOf(match, hall)!.Value;
        Assert.Equal((7, 1), (bonus.Count, bonus.Fitting));
        Assert.Equal(0.56f, bonus.Share, 4);
    }

    [Fact]
    public void ANeighbourCountsOnlyWhileItStandsFinished()
    {
        Match match = TestKeepers.OnFlatGround();
        TestMatches.SetGoods(match, SideId.Cyan, TestKeepers.Goods(wood: 100));
        EntityId press = TestKeepers.Put(match, TestKeepers.Press, 10, 10);
        EntityId den = TestKeepers.Put(match, TestKeepers.Den, 13, 10, underConstruction: true);
        Assert.Equal(0, CountOf(press));
        Assert.Null(TestKeepers.BonusOf(match, den));

        match.FinishConstruction(den);
        Assert.Equal(1, CountOf(press));

        Assert.True(TestOrders.OnBuilding(match, MatchOrderKind.Deconstruct, den).Succeeded);
        Assert.Equal(0, CountOf(press));
        Assert.Null(TestKeepers.BonusOf(match, den));
        Assert.True(TestOrders.OnBuilding(match, MatchOrderKind.CancelDeconstruct, den).Succeeded);
        Assert.Equal(1, CountOf(press));

        TestDamage.Destroy(match, den);
        Assert.Equal(0, CountOf(press));

        int CountOf(EntityId building) => TestKeepers.BonusOf(match, building)!.Value.Count;
    }

    [Fact]
    public void AnAllysOrAnEnemysBuildingIsNoNeighbour()
    {
        Match match = TestKeepers.OnFlatGround(MatchFormat.TwoVsTwo, factions: [.. Enumerable.Repeat(TestKeepers.Keepers, 4)]);
        SideId ally = MatchFormats.Sides(match.Settings.Format).First(side => side != SideId.Cyan && MatchFormats.AreAllies(match.Settings.Format, SideId.Cyan, side));
        SideId enemy = MatchFormats.EnemiesOf(match.Settings.Format, SideId.Cyan)[0];
        EntityId press = TestKeepers.Put(match, TestKeepers.Press, 10, 10);
        TestKeepers.Put(match, TestKeepers.Den, 13, 10, side: ally);
        TestKeepers.Put(match, TestKeepers.Den, 7, 10, side: enemy);

        Assert.Equal(0, TestKeepers.BonusOf(match, press)!.Value.Count);
    }

    [Fact]
    public void ADenTakesLessDamageButBringsNobodySooner()
    {
        Match match = TestKeepers.OnFlatGround();
        TestMatches.SetGoods(match, SideId.Cyan, []);
        EntityId den = TestKeepers.Put(match, TestKeepers.Den, 10, 10);
        TestKeepers.Put(match, TestKeepers.Press, 13, 10);
        int full = match.GetBuilding(den).Hp;

        Assert.False(TestMatches.RunUntil(match, () => match.Units.Count > 0, TestKeepers.DenSeconds - 0.1f));
        Assert.True(TestMatches.RunUntil(match, () => match.Units.Count > 0, 0.2f));

        // A Stinger's 50, less 16%.
        EntityId stinger = match.SpawnUnit(SideId.Orange, TestKeepers.Stinger, match.GetBuilding(den).Position + new Vector3(-2.5f, 0f, 0f));
        TestOrders.For(match, MatchOrderKind.Attack, [stinger], den);
        Assert.True(TestMatches.RunUntil(match, () => match.GetBuilding(den).Hp < full, 3f));
        Assert.Equal(full - 42, match.GetBuilding(den).Hp);
    }

    /// <summary>A Kiln's cycle takes 10 s; two neighbours of which one fits make it 24% faster.</summary>
    [Theory]
    [InlineData(false, 10f)]
    [InlineData(true, 8.06f)]
    public void AFactoryWorksFaster(bool hasNeighbours, float seconds)
    {
        Match match = TestKeepers.OnFlatGround();
        TestMatches.SetGoods(match, SideId.Cyan, TestKeepers.Goods(wood: 50));
        if (hasNeighbours)
        {
            TestKeepers.Put(match, TestMatches.Station, 13, 10);
            TestKeepers.Put(match, TestKeepers.Press, 7, 10);
        }

        TestKeepers.Put(match, TestKeepers.Kiln, 10, 10);
        int ore = OreOf(match);
        Assert.False(TestMatches.RunUntil(match, () => OreOf(match) > ore, seconds - 0.1f));
        Assert.True(TestMatches.RunUntil(match, () => OreOf(match) > ore, 0.25f));
    }

    /// <summary>The forecast is read from the view, as a LAN Guest does, and holds once everything placed stands.</summary>
    [Theory]
    [InlineData("test_kiln", BuildRotation.Deg0)]
    [InlineData("test_school", BuildRotation.Deg90)]
    [InlineData("test_den", BuildRotation.Deg0)]
    public void ThePreviewGivesTheNumbersTheFinishedBuildingGets(string placed, BuildRotation rotation)
    {
        DefinitionId definition = new(placed);
        Match match = TestKeepers.OnFlatGround();
        TestMatches.SetGoods(match, SideId.Cyan, TestKeepers.Goods(wood: 100));
        TestKeepers.Put(match, TestKeepers.Hall, 6, 10);
        TestKeepers.Put(match, TestKeepers.Press, 10, 7);
        TestKeepers.Put(match, TestMatches.Station, 13, 7);
        EntityId site = TestKeepers.Put(match, TestKeepers.Post, 13, 10, underConstruction: true);
        MatchView view = Observer.Observe(match, Viewer.Of(SideId.Cyan));
        PlacementCheck check = PlacementPreview.Check(view, match.Definitions, match.Settings, SideId.Cyan, definition, new BuildPlacement(10, 10, rotation));
        Assert.True(check.IsValid, check.Rejection.ToString());

        NeighbourForecast forecast = NeighbourForecast.Of(view, match.Definitions, SideId.Cyan, definition, check.Position, rotation)!;
        OrderOutcome outcome = TestMatches.Place(match, SideId.Cyan, definition, check.Placement);
        match.FinishConstruction(site);
        Assert.All(forecast.Neighbours, gain => Assert.Equal(gain.Before, TestKeepers.BonusOf(match, gain.Building)));
        match.FinishConstruction(outcome.Created);

        Assert.InRange(forecast.Neighbours.Count, 2, 3);
        Assert.Equal(forecast.Bonus, TestKeepers.BonusOf(match, outcome.Created));
        Assert.All(forecast.Neighbours, gain => Assert.Equal(gain.After, TestKeepers.BonusOf(match, gain.Building)));
        Assert.All(forecast.Neighbours, gain => Assert.True(gain.After.Share > gain.Before.Share));
    }

    [Fact]
    public void AFactionWithoutTheRuleHasNoForecastAndNoBonus()
    {
        Match match = TestKeepers.OnFlatGround();
        EntityId station = TestKeepers.Put(match, TestMatches.Station, 10, 10, side: SideId.Orange);
        TestKeepers.Put(match, TestMatches.Station, 13, 10, side: SideId.Orange);

        Assert.Null(TestKeepers.BonusOf(match, station));
        Assert.Null(NeighbourForecast.Of(Observer.Observe(match, Viewer.Of(SideId.Orange)), match.Definitions, SideId.Orange, TestMatches.Station, Vector3.Zero, BuildRotation.Deg0));
    }

    private static int OreOf(Match match) => TestMatches.GoodsOf(match, SideId.Cyan)[ShippedGoods.Ore];
}
