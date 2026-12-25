using System.Linq;
using System.Numerics;
using NexusClash.Simulation.Matches;
using NexusClash.Simulation.Net;
using NexusClash.Simulation.Orders;
using NexusClash.Simulation.Tests.Shared;
using NexusClash.Simulation.Units;
using NexusClash.Simulation.Views;

namespace NexusClash.Simulation.Tests.Stealing;

/// <summary>What the thief, the victim, their allies and a Spectator see of a theft, on the Host and over LAN.</summary>
public sealed class StealingViewTests
{
    // In 2v2 Cyan and Orange are one Team; Lime and Magenta the other.
    private static readonly Viewer _thief = Viewer.Of(SideId.Cyan);
    private static readonly Viewer _thiefsAlly = Viewer.Of(SideId.Orange);
    private static readonly Viewer _victim = Viewer.Of(SideId.Lime);
    private static readonly Viewer _victimsAlly = Viewer.Of(SideId.Magenta);
    private static readonly Viewer[] _all = [_thief, _thiefsAlly, _victim, _victimsAlly, Viewer.Spectator];

    [Fact]
    public void OnlyTheVictimAndSpectatorsAreToldWhatWasTakenAndNeverByWhom()
    {
        Match match = Stage(out EntityId thief, out EntityId station);
        Assert.True(TestOrders.For(match, MatchOrderKind.Steal, [thief], station).Succeeded);

        TickEvent[] events;
        do
        {
            events = [.. match.Step().Events];
        }
        while (match.GetUnit(thief).Stolen == null && match.Tick < 1000);

        GoodsStolen notice = new(match.Tick - 1, SideId.Lime, match.GetBuilding(station).Position, station, ShippedGoods.Wood, TestThieves.Amount);
        foreach (Viewer viewer in _all)
        {
            MatchView view = Observer.Observe(match, viewer);
            GoodsStolen[] told = [.. MatchSnapshot.Decode(MatchSnapshot.Encode(view, [.. Observer.FilterEvents(events, null, view)])).Events.OfType<GoodsStolen>()];
            Assert.Equal(viewer == _victim || viewer.IsSpectator ? [notice] : [], told);
        }
    }

    [Fact]
    public void WhoeverHasTheThiefInSightSeesThatItCarriesAndOnlyItsTeamWhat()
    {
        Match match = Stage(out EntityId thief, out EntityId station);
        TestThieves.StealFrom(match, thief, station);

        foreach (Viewer viewer in _all)
        {
            Assert.True(See(match, viewer).TryGetUnit(thief, out UnitView unit));
            Assert.Equal(UnitConditionFlags.CarriesStolenGoods, unit.Conditions);
            bool knows = viewer == _thief || viewer == _thiefsAlly || viewer.IsSpectator;
            Assert.Equal(knows ? TestThieves.Amount : null, unit.Detail?.CargoAmount);
        }

        // Its way home leads out of the victim's sight.
        Assert.True(TestMatches.RunUntil(match, () => !See(match, _victim).TryGetUnit(thief, out _), 10f));
        Assert.True(See(match, _thief).TryGetUnit(thief, out UnitView carrying));
        Assert.Equal(new UnitActivity(UnitActivityKind.CarryingStolenGoods, TestThieves.Hq, ShippedGoods.Wood), carrying.Detail!.Activity);
    }

    [Fact]
    public void ItsSideSeesWhereAThiefGoesAndWhatItDoes()
    {
        Match match = Stage(out EntityId thief, out EntityId station);
        Assert.True(TestOrders.For(match, MatchOrderKind.Steal, [thief], station).Succeeded);

        UnitDetail walking = Detail();
        Assert.Equal(new UnitActivity(UnitActivityKind.MovingToSteal, TestMatches.Station), walking.Activity);
        Assert.Equal(new RoutePoint(MatchOrderKind.Steal, match.GetBuilding(station).Position), walking.Route!.Current);
        Assert.True(walking.EndsWithLoopingOrder);
        Assert.False(walking.IsIdle);

        Assert.True(TestMatches.RunUntil(match, () => Detail().Activity.Kind == UnitActivityKind.Stealing, 10f));

        UnitDetail Detail()
        {
            Assert.True(See(match, _thief).TryGetUnit(thief, out UnitView unit));
            return unit.Detail!;
        }
    }

    private static MatchView See(Match match, Viewer viewer)
    {
        MatchView view = Observer.Observe(match, viewer);
        Assert.Equal(view with { Fog = null }, MatchSnapshot.Decode(MatchSnapshot.Encode(view, [])).View);
        return view;
    }

    private static Match Stage(out EntityId thief, out EntityId station)
    {
        Match match = TestThieves.OnFlatGround(MatchFormat.TwoVsTwo, fogOfWar: true);
        match.AddBuilding(SideId.Cyan, TestThieves.Hq, new Vector3(-16f, 0f, 0f));
        station = match.AddBuilding(SideId.Lime, TestMatches.Station, new Vector3(8f, 0f, 0f));
        thief = match.SpawnUnit(SideId.Cyan, TestThieves.Filcher, new Vector3(4f, 0f, 0f));
        TestMatches.SetGoods(match, SideId.Lime, [new(ShippedGoods.Wood, 50)]);
        match.Fog.Refresh();
        return match;
    }
}
