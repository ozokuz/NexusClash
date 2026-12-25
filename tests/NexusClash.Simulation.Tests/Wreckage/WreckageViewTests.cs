using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Matches;
using NexusClash.Simulation.Net;
using NexusClash.Simulation.Orders;
using NexusClash.Simulation.Tests.Shared;
using NexusClash.Simulation.Views;
using Xunit;

namespace NexusClash.Simulation.Tests.Wreckage;

/// <summary>What the owner, an ally, an enemy and a Spectator see of Piles and of a Cranked building, on the Host and over LAN.</summary>
public class WreckageViewTests
{
    // In 2v2 Cyan and Orange are one Team; Lime and Magenta the other.
    private static readonly Viewer _owner = Viewer.Of(SideId.Cyan);
    private static readonly Viewer _ally = Viewer.Of(SideId.Orange);
    private static readonly Viewer _enemy = Viewer.Of(SideId.Lime);

    /// <summary>Cyan's Tinkers have a Cranked Shack in the west and a Pile lies beside it; Lime's Worker stands far off in the east until <paramref name="enemyNear"/>.</summary>
    private static Match Stage(bool enemyNear, out EntityId shack, out EntityId pile)
    {
        Match match = TestTinkers.OnFlatGround(MatchFormat.TwoVsTwo, fogOfWar: true);
        shack = match.AddBuilding(SideId.Cyan, TestTinkers.Shack, new Vector3(-14f, 0f, 0f));
        pile = match.AddPile(TestTinkers.Scrap, new Vector3(-10f, 0f, 0f), 9, TestTinkers.ScrapSeconds);
        match.SpawnUnit(SideId.Lime, TestMatches.Worker, enemyNear ? new Vector3(-6f, 0f, 0f) : new Vector3(17f, 0f, 0f));
        Assert.True(TestOrders.OnBuilding(match, MatchOrderKind.SetCranked, shack, 1).Succeeded);
        TestMatches.RunTicks(match, 2);
        return match;
    }

    private static MatchView See(Match match, Viewer viewer)
    {
        MatchView view = Observer.Observe(match, viewer);
        Assert.Equal(view with { Fog = null }, MatchSnapshot.Decode(MatchSnapshot.Encode(view, [])).View);
        return view;
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void WhoeverSeesTheGroundSeesThePileAndTheCrank(bool enemyNear)
    {
        Match match = Stage(enemyNear, out EntityId shack, out EntityId pile);

        foreach (Viewer viewer in new[] { _owner, _ally, Viewer.Spectator, _enemy })
        {
            MatchView view = See(match, viewer);
            if (viewer == _enemy && !enemyNear)
            {
                Assert.Empty(view.Piles);
                Assert.False(view.TryGetBuilding(shack, out _));
                continue;
            }

            GroundPileView seen = Assert.Single(view.Piles);
            Assert.Equal((pile, TestTinkers.Scrap, 9), (seen.Id, seen.Good, seen.Amount));
            Assert.True(view.TryGetBuilding(shack, out BuildingView building));
            Assert.Equal(BuildingConditionFlags.Cranked, building.Conditions);
        }
    }

    [Fact]
    public void ARememberedBuildingDoesntTellThatItIsCranked()
    {
        Match match = Stage(enemyNear: true, out EntityId shack, out _);
        EntityId scout = match.Units.Single().Id;

        TestOrders.Move(match, [scout], new Vector3(17f, 0f, 0f));
        Assert.True(TestMatches.RunUntil(match, () => match.IsUnitIdle(scout), 20f));

        MatchView view = See(match, _enemy);
        Assert.True(view.TryGetBuilding(shack, out BuildingView remembered));
        Assert.True(remembered.IsRemembered);
        Assert.Equal(BuildingConditionFlags.None, remembered.Conditions);
        Assert.Empty(view.Piles);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void AnExplosionPlaysForWhoeverSawTheBuilding(bool enemyNear)
    {
        Match match = Stage(enemyNear, out EntityId shack, out _);
        Dictionary<Viewer, bool> played = new() { [_owner] = false, [_ally] = false, [_enemy] = false, [Viewer.Spectator] = false };
        while (match.TryGetBuilding(shack, out _))
        {
            Dictionary<Viewer, MatchView> before = played.Keys.ToDictionary(viewer => viewer, viewer => Observer.Observe(match, viewer));
            TickResult result = match.Step();
            foreach (Viewer viewer in played.Keys.ToList())
            {
                played[viewer] |= Observer.FilterEvents(result.Events, before[viewer], Observer.Observe(match, viewer)).OfType<BuildingExploded>().Any();
            }
        }

        Assert.Equal((true, true, enemyNear, true), (played[_owner], played[_ally], played[_enemy], played[Viewer.Spectator]));
    }

    [Fact]
    public void AWorkerAtAPileTellsWhatItGathersAndWhereItGoes()
    {
        Match match = Stage(enemyNear: false, out _, out EntityId pile);
        match.AddBuilding(SideId.Cyan, TestTinkers.Hq, new Vector3(-14f, 0f, 10f));
        EntityId tinker = match.SpawnUnit(SideId.Cyan, TestTinkers.Tinker, new Vector3(-5f, 0f, 0f));
        Assert.True(TestOrders.For(match, MatchOrderKind.GatherPile, [tinker], pile).Succeeded);

        UnitDetail walking = Detail();
        Assert.Equal(new UnitActivity(UnitActivityKind.MovingToPile, null, TestTinkers.Scrap), walking.Activity);
        Assert.Equal(new RoutePoint(MatchOrderKind.GatherPile, new Vector3(-10f, 0f, 0f)), walking.Route!.Current);
        Assert.False(walking.EndsWithLoopingOrder);

        Assert.True(TestMatches.RunUntil(match, () => Detail().Activity.Kind == UnitActivityKind.Gathering, 5f));
        Assert.Equal(TestTinkers.Scrap, Detail().Activity.Good);
        Assert.True(TestMatches.RunUntil(match, () => Detail().Activity.Kind == UnitActivityKind.ReturningCargo, 10f));
        Assert.Equal(TestTinkers.Hq, Detail().Activity.Subject);

        UnitDetail Detail()
        {
            Assert.True(See(match, _owner).TryGetUnit(tinker, out UnitView unit));
            return unit.Detail!;
        }
    }
}
