using System.Linq;
using System.Numerics;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Goods;
using NexusClash.Simulation.Matches;
using NexusClash.Simulation.Orders;
using NexusClash.Simulation.Tests.Shared;
using NexusClash.Simulation.Weather;
using Xunit;

namespace NexusClash.Simulation.Tests.Weather;

/// <summary>The wind of a Storm on the Long Frost (<see cref="GaleRecord"/>): it pushes who is out in it and hurts nobody by itself.</summary>
public sealed class GaleTests
{
    private static readonly Vector3 _open = new(8f, 0f, 0f);

    [Fact]
    public void WhoWalksWithTheWindGoesFasterAndAgainstItSlowerButNotInTheLee()
    {
        Match match = Begin();
        Vector3 wind = WindOf(match);
        float with = Walked(match, wind);
        float against = Walked(match, -wind);
        float across = Walked(match, new Vector3(wind.Z, 0f, -wind.X));
        Assert.True(with > across * 1.15f && against < across * 0.85f, $"{with:0.00} m with it, {against:0.00} m against it, {across:0.00} m across.");

        // Behind a long wall of halls to windward nothing of it is left.
        Match sheltered = Begin();
        for (int along = -3; along <= 3; along++)
        {
            sheltered.AddBuilding(SideId.Cyan, TestColonies.Depot, _open - (wind * 5f) + (new Vector3(wind.Z, 0f, -wind.X) * (along * 3f)));
        }

        Assert.InRange(Walked(sheltered, wind), across * 0.9f, (with + across) * 0.5f);
    }

    /// <summary>Somebody with a bow has to come closer than else before the shot gets there.</summary>
    [Fact]
    public void ShotsInTheOpenFallShort()
    {
        float calm = DistanceOfTheFirstShot(Begin(isStorm: false));
        float windy = DistanceOfTheFirstShot(Begin());
        Assert.True(calm > windy + 1f, $"{calm:0.0} m in the Calm, {windy:0.0} m in the wind.");
    }

    [Fact]
    public void LooseGoodsBlowAwayWhileItBlows()
    {
        Match match = Begin(isStorm: false);
        EntityId depot = match.AddBuilding(SideId.Cyan, TestColonies.Depot, _open);
        match.StageGoods(depot, StoreRole.Depot, [new GoodAmount(ShippedGoods.Wood, 40)]);
        TestMatches.Order(match, SideId.Cyan, MatchOrder.DebugDestroy(SideId.Cyan, depot));
        TestMatches.RunTicks(match, TickRate.TicksPerSecond);
        int fallen = Loose(match);
        TestMatches.RunTicks(match, 20 * TickRate.TicksPerSecond);
        Assert.Equal(fallen, Loose(match));

        match.StageWeather(WeatherPhase.Storm, 100f);
        TestMatches.RunTicks(match, 30 * TickRate.TicksPerSecond);
        Assert.InRange(Loose(match), 1, fallen - 1);
        Assert.Null(match.FindGoodsError());
    }

    private static int Loose(Match match) => match.Piles.Sum(pile => pile.Amount);

    /// <summary>A colony of Robots, whom the Cold that comes with the wind doesn't hurt.</summary>
    private static Match Begin(bool isStorm = true)
    {
        Match match = TestColonies.Begin(TestFactions.Clankers, world: TestColonies.LongFrost);
        if (isStorm)
        {
            match.StageWeather(WeatherPhase.Storm, 120f);
        }

        return match;
    }

    private static Vector3 WindOf(Match match) => new((float)SimMath.Sin(match.ComingStorm.WindYaw), 0f, (float)SimMath.Cos(match.ComingStorm.WindYaw));

    private static float Walked(Match match, Vector3 direction)
    {
        EntityId walker = match.SpawnUnit(SideId.Cyan, TestColonies.WorkerOf(match), _open);
        TestMatches.RunTicks(match, 2);
        TestOrders.Move(match, [walker], _open + (direction * 12f));
        Vector3 from = match.GetUnit(walker).Position;
        TestMatches.RunTicks(match, 2 * TickRate.TicksPerSecond);
        float walked = Vector3.Distance(from, match.GetUnit(walker).Position);
        TestMatches.Order(match, SideId.Cyan, MatchOrder.DebugDestroy(SideId.Cyan, walker));
        TestMatches.RunTicks(match, 2);
        return walked;
    }

    private static float DistanceOfTheFirstShot(Match match)
    {
        DefinitionId archer = match.Definitions.Units.Where(unit => unit is { Weapon.Range: > 6f, Hero: null }).OrderBy(unit => unit.Id.Value).First().Id;
        EntityId shooter = match.SpawnUnit(SideId.Cyan, archer, _open + new Vector3(0f, 0f, -14f));
        match.GetUnit(shooter).Weapon!.Ammo = 5;
        EntityId target = match.AddBuilding(SideId.Orange, TestColonies.Depot, _open + new Vector3(0f, 0f, 14f));
        Assert.Equal(OrderRejection.None, TestOrders.For(match, MatchOrderKind.Attack, [shooter], target).Rejection);
        Assert.True(TestMatches.RunUntil(match, () => match.GetBuilding(target).Hp < match.GetBuilding(target).MaxHp, 30f), "It never fired.");
        return Vector3.Distance(match.GetUnit(shooter).Position, match.GetBuilding(target).Position);
    }
}
