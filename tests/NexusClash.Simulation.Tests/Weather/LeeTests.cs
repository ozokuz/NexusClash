using System;
using System.Linq;
using System.Numerics;
using NexusClash.Simulation.Buildings;
using NexusClash.Simulation.Carts;
using NexusClash.Simulation.Cover;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Goods;
using NexusClash.Simulation.Matches;
using NexusClash.Simulation.Orders;
using NexusClash.Simulation.Tests.Shared;
using NexusClash.Simulation.Units;
using NexusClash.Simulation.Views;
using NexusClash.Simulation.Weather;
using Xunit;

namespace NexusClash.Simulation.Tests.Weather;

/// <summary>The lee: what trees keep the Storm off, how they lose that when they are felled, and how they grow back.</summary>
public sealed class LeeTests
{
    private static readonly DefinitionId _lee = new("lee");
    private static readonly DefinitionId _sapling = new("sapling");
    private static readonly Vector3 _place = new(10f, 0f, 8f);

    [Fact]
    public void WhoStandsBehindTreesComesToNoHarmUntilOneIsFelled()
    {
        Match match = TestColonies.Begin();
        EntityId behind = match.SpawnUnit(SideId.Cyan, TestColonies.WorkerOf(match), _place);
        EntityId before = match.SpawnUnit(SideId.Cyan, TestColonies.WorkerOf(match), _place - (WindOf(match) * 12f));
        EntityId[] trees = PlantBelt(match, _place);
        match.StageWeather(WeatherPhase.Storm);
        TestMatches.RunTicks(match, 10 * TickRate.TicksPerSecond);

        UnitState safe = match.GetUnit(behind);
        Assert.Equal(safe.MaxHp, safe.Hp);
        Assert.True(match.GetUnit(before).Hp < safe.MaxHp);
        Assert.DoesNotContain(behind, match.WeatherOf(SideId.Cyan)!.Caught);

        long cast = match.Cover!.CellsCast;
        match.ExtractFromDeposit(trees[0], 1000);
        TestMatches.RunTicks(match, 10 * TickRate.TicksPerSecond);
        Assert.True(match.GetUnit(behind).Hp < safe.MaxHp);
        Assert.InRange(match.Cover.CellsCast - cast, 1, 150);
    }

    /// <summary>A wood shelters as far behind it as its fill says, wherever along its edge one stands, and not further.</summary>
    [Fact]
    public void AWoodSheltersAFewMetresBehindIt()
    {
        Match match = TestColonies.BeginWith(_ => FilledMaps.Definitions);
        match.StageWeather(WeatherPhase.Omen);
        Vector3 wind = WindOf(match);
        bool isAlongX = MathF.Abs(wind.X) > MathF.Abs(wind.Z);
        Vector3 back = isAlongX ? new Vector3(MathF.Sign(wind.X), 0f, 0f) : new Vector3(0f, 0f, MathF.Sign(wind.Z));
        Vector3 aside = isAlongX ? Vector3.UnitZ : Vector3.UnitX;
        FillRecord trees = match.Environment.Fills[0];
        for (int i = 0; i < 3 * 9; i++)
        {
            match.AddFill(trees.Id, _place + (aside * 3f * ((i % 9) - 4)) - (back * 3f * (i / 9)), FillDensity.Dense);
        }

        TestMatches.RunTicks(match, 1);
        Vector3 edge = match.Deposits[4].Position + (back * trees.Footprint.X * 0.5f);
        float straight = Vector3.Dot(wind, back) * trees.Covers[0].Reach;
        for (float along = -3f; along <= 3f; along++)
        {
            Assert.True(match.IsCovered(_lee, edge + (aside * along) + (back * (straight - 0.6f)), SideId.Cyan), $"No lee {along} m along the edge.");
            Assert.False(match.IsCovered(_lee, edge + (aside * along) + (back * (trees.Covers[0].Reach + 2f)), SideId.Cyan), $"The lee {along} m along the edge is too long.");
        }
    }

    /// <summary>The strip is long behind a wall that stands across the wind, and there is none before it.</summary>
    [Fact]
    public void ALeeWallCoversALongStripBehindItAndNothingBeforeIt()
    {
        Match match = TestColonies.Begin();
        match.StageWeather(WeatherPhase.Omen);
        Vector3 wind = WindOf(match);
        BuildRotation across = System.MathF.Abs(wind.X) > System.MathF.Abs(wind.Z) ? BuildRotation.Deg90 : BuildRotation.Deg0;
        EntityId wall = match.AddBuilding(SideId.Cyan, new DefinitionId("lee_wall"), _place, across);
        TestMatches.RunTicks(match, 1);
        Vector3 at = match.GetBuilding(wall).Position;

        Assert.True(match.IsCovered(_lee, at + (wind * 12f), SideId.Orange));
        Assert.False(match.IsCovered(_lee, at - (wind * 3f), SideId.Cyan));
    }

    [Fact]
    public void ACartGoesOnInTheLeeAndWaitsWhereItEnds()
    {
        (Match match, EntityId west, EntityId east, EntityId id) = TestCarts.TwoDepots();
        TestCarts.Draw(match, west, east, TestCarts.Wood);
        CartState cart = TestCarts.CartOf(match, id);
        Assert.True(TestMatches.RunUntil(match, () => cart.IsOnRoad && cart.Position.X > -4f, 60f), TestCarts.Describe(cart));
        PlantBelt(match, cart.Position);
        match.StageWeather(WeatherPhase.Storm);
        Vector3 from = cart.Position;
        Assert.True(TestMatches.RunUntil(match, () => cart.Activity == CartActivity.WaitsOutStorm, 60f), TestCarts.Describe(cart));

        Assert.True(cart.Position.X > from.X + 0.5f, TestCarts.Describe(cart));
        Assert.False(match.IsCovered(_lee, cart.Position, SideId.Cyan));
    }

    [Fact]
    public void LightningSparesABuildingInTheLee()
    {
        Match match = TestPower.Begin("environments.forest_world.Storm.Hazards.lightning.Strikes.Reach=200");
        EntityId pylon = TestPower.Add(match, TestPower.Pylon, _place.X, _place.Z);
        match.StageWeather(WeatherPhase.Omen);
        Assert.Equal(pylon, match.StrikeTarget(0).Target);

        EntityId[] trees = PlantBelt(match, match.GetBuilding(pylon).Position);
        match.StageWeather(WeatherPhase.Omen);
        TestMatches.RunTicks(match, 1);
        Assert.Contains(match.StrikeTarget(0).Target, trees);
    }

    [Fact]
    public void APlantedTreeProtectsOnceItIsGrownAndNobodyFellsItUnasked()
    {
        Match match = TestColonies.Begin(changes: ["modes.long_combined.DepositGrowth.SlowRefillSeconds=60"]);
        Vector3[] places = BeltPlaces(match, _place);
        EntityId[] workers = TestColonies.WorkersOf(match);
        foreach (Vector3 place in places)
        {
            OrderOutcome placed = TestMatches.Place(match, SideId.Cyan, _sapling, place);
            Assert.True(placed.Succeeded, $"No sapling goes there: {placed.Rejection}.");
            EntityId site = placed.Created;
            Assert.True(TestColonies.Carry(match, [workers[0]], site).Succeeded);
            TestOrders.Queue(match, MatchOrderKind.Build, [workers[0]], site);
            Assert.True(TestMatches.RunUntil(match, () => !match.TryGetBuilding(site, out _), 60f), "Nobody planted it.");
        }

        Assert.DoesNotContain(match.Buildings, building => building.Definition == _sapling);
        Assert.Null(match.FindGoodsError());
        Assert.Equal(places.Length, match.Deposits.Count);
        TestMatches.RunTicks(match, 1);
        Assert.False(match.IsCovered(_lee, _place, SideId.Cyan));

        EntityId station = match.AddBuilding(SideId.Cyan, StationOf(match), places[1] - (WindOf(match) * 6f));
        TestOrders.For(match, MatchOrderKind.AssignWorker, [workers[0]], station);
        TestMatches.RunTicks(match, 10 * TickRate.TicksPerSecond);

        SimulationKeyframe keyframe = match.CaptureKeyframe();
        TestMatches.RunTicks(match, 45 * TickRate.TicksPerSecond);
        Assert.True(match.IsCovered(_lee, _place, SideId.Cyan));
        Assert.All(match.Deposits, deposit => Assert.Equal(DepositYouth.PlantedAndGrown, deposit.Youth));
        ulong hash = match.ComputeStateHash();
        match.RestoreKeyframe(keyframe);
        TestMatches.RunTicks(match, 45 * TickRate.TicksPerSecond);
        Assert.Equal(hash, match.ComputeStateHash());
    }

    [Fact]
    public void AFelledTreeComesBackYoungAndNoHeroTakesItUnasked()
    {
        Match match = TestColonies.Begin(TestHeroes.Clankers, changes: ["modes.long_combined.DepositGrowth.ReturnSeconds=5"]);
        EntityId[] trees = PlantBelt(match, _place);
        foreach (EntityId tree in trees)
        {
            match.ExtractFromDeposit(tree, 1000);
        }

        Assert.True(TestMatches.RunUntil(match, () => match.Deposits.All(tree => !tree.IsDepleted), 10f));
        Assert.All(match.Deposits, tree => Assert.Equal(DepositYouth.Regrown, tree.Youth));

        UnitState hero = match.GetUnit(match.SpawnUnit(SideId.Cyan, ShippedHeroes.Bulwark, match.GetDeposit(trees[1]).Position + (WindOf(match) * 2f)));
        TestHeroes.RunSeconds(match, 5f);
        Assert.Equal(0, hero.Hero!.CargoAmount);
    }

    [Fact]
    public void AViewerKnowsTheLeeFromWhatItSawAndNotBeforeItKnowsTheWind()
    {
        Match match = TestColonies.Begin(fogOfWar: true);
        EntityId[] trees = PlantBelt(match, _place);
        EntityId hut = match.AddBuilding(SideId.Cyan, TestWeather.Rod, _place);
        EntityId scout = match.SpawnUnit(SideId.Cyan, TestColonies.WorkerOf(match), _place + new Vector3(2f, 0f, 0f));
        TestMatches.RunTicks(match, 2);
        KnownCover known = KnownCover.For(match.Definitions, match.Settings)!;
        known.Update(Observer.Observe(match, Viewer.Of(SideId.Cyan)), SideId.Cyan);
        Assert.False(known.IsKnown || known.IsCovered(_place));

        match.StageWeather(WeatherPhase.Omen);
        MatchView view = Observer.Observe(match, Viewer.Of(SideId.Cyan));
        known.Update(view, SideId.Cyan);
        Assert.True(known.IsKnown && known.IsCovered(_place));
        Assert.Equal(hut, Assert.Single(known.SparedBy(trees[0], view)).Id);
        Assert.Equal(trees, known.Guards(view).Order());

        TestOrders.Move(match, [scout], new Vector3(-20f, 0f, -20f));
        TestMatches.RunTicks(match, 15 * TickRate.TicksPerSecond);
        match.ExtractFromDeposit(trees[0], 1000);
        TestMatches.RunTicks(match, 2);
        known.Update(Observer.Observe(match, Viewer.Of(SideId.Cyan)), SideId.Cyan);
        Assert.False(match.IsCovered(_lee, _place, SideId.Cyan));
        Assert.True(known.IsCovered(_place));
    }

    private static DefinitionId StationOf(Match match) => match.Definitions.Buildings.First(building => building.StationGood == TestCarts.Wood).Id;

    private static Vector3 WindOf(Match match) => new((float)SimMath.Sin(match.ComingStorm.WindYaw), 0f, (float)SimMath.Cos(match.ComingStorm.WindYaw));

    /// <summary>Three grown trees side by side, a few metres from <paramref name="place"/> towards where the wind of the next Storm comes from.</summary>
    private static EntityId[] PlantBelt(Match match, Vector3 place) => [.. BeltPlaces(match, place).Select(at => match.AddDeposit(TestCarts.Wood, at, 100))];

    private static Vector3[] BeltPlaces(Match match, Vector3 place)
    {
        Vector3 wind = WindOf(match);
        Vector3 aside = MathF.Abs(wind.X) > MathF.Abs(wind.Z) ? Vector3.UnitZ : Vector3.UnitX;
        return [.. new[] { -1f, 0f, 1f }.Select(step => place - (wind * 5f) + (aside * step * 3f))];
    }
}
