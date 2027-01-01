using System.Linq;
using System.Numerics;
using NexusClash.Simulation.Buildings;
using NexusClash.Simulation.Cover;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Goods;
using NexusClash.Simulation.Matches;
using NexusClash.Simulation.Orders;
using NexusClash.Simulation.Tests.Shared;
using NexusClash.Simulation.Views;
using NexusClash.Simulation.Weather;
using Xunit;

namespace NexusClash.Simulation.Tests.People;

/// <summary>The cold of the Long Frost: what a fire keeps warm, what work keeps warm, and what becomes of a building that has neither (<see cref="WarmthRecord"/>).</summary>
public sealed class WarmthTests
{
    private static readonly DefinitionId _hearth = new("hearth");
    private static readonly DefinitionId _coal = new("coal");
    private static readonly DefinitionId _farm = new("farm");
    private static readonly Vector3 _farAway = new(6f, 0f, 0f);

    /// <summary>First slower, then not at all, and after new fuel all is as it was.</summary>
    [Fact]
    public void WhatStandsByAFireThatGoesOutSlowsDownThenFreezesAndThawsByTheNextFire()
    {
        Match match = Begin();
        WarmthRecord cold = match.Environment.Warmth!;
        EntityId sawmill = match.AddBuilding(SideId.Cyan, TestColonies.Sawmill, _farAway + new Vector3(0f, 0f, 6f));
        TestColonies.Crew(match, sawmill);
        EntityId hearth = Fire(match, _farAway, coal: 1);
        Run(match, 15);
        Assert.False(WarmthOf(match, sawmill).IsCold);
        float warm = match.WorkSpeedOf(match.GetBuilding(sawmill));

        Run(match, 10);
        Assert.True(WarmthOf(match, sawmill) is { IsCold: true, IsFrozen: false });
        Assert.Equal(warm * cold.ColdPercent / 100f, match.WorkSpeedOf(match.GetBuilding(sawmill)), 3);
        Run(match, cold.FreezeSeconds);
        Assert.True(WarmthOf(match, sawmill).IsFrozen);
        Assert.Equal(0f, match.WorkSpeedOf(match.GetBuilding(sawmill)));

        match.StageGoods(hearth, StoreRole.InTray, [new GoodAmount(_coal, 5)]);
        Run(match, cold.ThawSeconds + 3);
        Assert.True(WarmthOf(match, sawmill) is { IsCold: false, IsFrozen: false });
        Assert.Null(match.FindGoodsError());
    }

    /// <summary>A row of sawmills, each beside the next, of which only the first is near the fire. The work of each keeps the next warm, but not without a fire at the end of the row.</summary>
    [Fact]
    public void ABuildingAtWorkWarmsTheOneBesideItButARowWithoutAFireFreezes()
    {
        Match match = Begin();
        float width = BuildGrid.FootprintOf(match.Definitions.GetBuilding(TestColonies.Sawmill), BuildRotation.Deg0).X;
        EntityId[] row = [.. Enumerable.Range(0, 3).Select(place => match.AddBuilding(SideId.Cyan, TestColonies.Sawmill, _farAway + new Vector3((place * width) - 8f, 0f, -12f)))];
        EntityId alone = match.AddBuilding(SideId.Cyan, TestColonies.Sawmill, _farAway + new Vector3(12f, 0f, 14f));
        foreach (EntityId sawmill in row.Append(alone))
        {
            match.StageGoods(sawmill, StoreRole.InTray, [new GoodAmount(ShippedGoods.Wood, 10)]);
            TestColonies.Crew(match, sawmill);
        }

        Fire(match, _farAway + new Vector3(-8f, 0f, -18f), coal: 1);
        Run(match, 10);
        Assert.All(row, sawmill => Assert.False(WarmthOf(match, sawmill).IsCold));
        Assert.True(WarmthOf(match, alone).IsCold);

        Run(match, 15);
        Assert.All(row, sawmill => Assert.True(WarmthOf(match, sawmill).IsCold));
    }

    /// <summary>The way out for a colony without any fuel: who digs the fuel goes on, while every other Station freezes shut.</summary>
    [Fact]
    public void AStationThatGathersWhatTheFiresBurnNeverFreezes()
    {
        Match match = Begin();
        EntityId coal = match.AddBuilding(SideId.Cyan, new DefinitionId("coal_station"), _farAway);
        EntityId stone = match.AddBuilding(SideId.Cyan, new DefinitionId("stone_station"), _farAway + new Vector3(0f, 0f, 12f));
        Run(match, match.Environment.Warmth!.FreezeSeconds + 2);

        Assert.False(WarmthOf(match, coal).IsCold);
        Assert.True(WarmthOf(match, stone).IsFrozen);
    }

    [Fact]
    public void WhoMindsNoColdHasNoHearthsAndNeverFreezesAndNobodyDoesInTheForest()
    {
        Match robots = Begin(TestFactions.Clankers);
        EntityId sawmill = robots.AddBuilding(SideId.Cyan, TestColonies.Sawmill, _farAway);
        Run(robots, 5);

        Assert.False(WarmthOf(robots, sawmill).IsCold);
        Assert.False(robots.Definitions.HasBuilding(_hearth));
        Assert.False(TestColonies.Begin().Definitions.HasBuilding(_hearth));
    }

    /// <summary>On a whole Map: every Side opens with a fire that burns and fuel for the first Storm.</summary>
    [Fact]
    public void EachSideThatMindsTheColdOpensWithALitHearthBesideItsHq()
    {
        Match match = TestColonies.BeginOnMap(TestColonies.LongFrost, ShippedElarans.Id);
        Run(match, 2);
        foreach (SideId side in match.Buildings.Where(match.IsHq).Select(hq => hq.Side).ToArray())
        {
            BuildingState hearth = Assert.Single(match.Buildings, building => building.Side == side && building.Definition == _hearth);
            Assert.False(match.IsFireOut(hearth));
            Assert.InRange(Vector3.Distance(hearth.Position, match.GetBuilding(match.StartingHqOf(side)).Position), 0f, 16f);
            Assert.True(TestColonies.In(match, match.StartingHqOf(side), StoreRole.Depot)[_coal] > 0);
        }
    }

    /// <summary>A viewer's hint and the match agree: a Farm stands by a hot spring and nowhere else, while another building doesn't care.</summary>
    [Fact]
    public void AFarmStandsOnlyByAHotSpring()
    {
        Match match = Begin();
        match.StagePlace(new DefinitionId("hot_spring"), _farAway);
        Run(match, 1);
        Vector3 beside = _farAway + new Vector3(0f, 0f, 7f);
        Vector3 away = _farAway + new Vector3(0f, 0f, 20f);

        Assert.Equal(OrderRejection.NeedsItsGround, TestMatches.Place(match, SideId.Cyan, _farm, away).Rejection);
        Assert.Equal(PlacementRejection.NeedsItsGround, Hint(match, away));
        Assert.Equal(PlacementRejection.None, Hint(match, beside));
        Assert.True(TestMatches.Place(match, SideId.Cyan, _farm, beside).Succeeded);
        Assert.True(TestMatches.Place(match, SideId.Cyan, TestColonies.Depot, away).Succeeded);
    }

    /// <summary>The Cold of a Storm asks each fire for twice the Coal. One that its Side lets burn low needs no more than else, and leaves half its ring out in the Cold, with whoever stands there.</summary>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void InAStormAFireBurnsTwiceAsMuchOrWarmsHalfAsFar(bool staysLow)
    {
        Match match = Begin();
        EntityId hearth = Fire(match, _farAway, coal: 10);
        EntityId near = match.SpawnUnit(SideId.Cyan, TestColonies.WorkerOf(match), _farAway + new Vector3(0f, 0f, 4f));
        EntityId far = match.SpawnUnit(SideId.Cyan, TestColonies.WorkerOf(match), _farAway + new Vector3(0f, 0f, 8f));
        EntityId outside = match.SpawnUnit(SideId.Cyan, TestColonies.WorkerOf(match), _farAway + new Vector3(0f, 0f, 16f));
        if (staysLow)
        {
            Assert.True(TestMatches.Order(match, SideId.Cyan, MatchOrder.SetHearth(SideId.Cyan, hearth, burnsDouble: false)).Succeeded);
        }

        match.StageWeather(WeatherPhase.Storm, 100f);
        Run(match, 1);
        int before = TestColonies.In(match, hearth, StoreRole.InTray)[_coal];
        int seconds = match.Definitions.GetBuilding(_hearth).Hearth!.Seconds;
        Run(match, 7);
        Assert.False(match.GetUnit(near).IsDamaged);
        Assert.Equal(staysLow, match.GetUnit(far).IsDamaged);
        Assert.True(match.GetUnit(outside).IsDamaged);
        Run(match, (2 * seconds) - 7);
        Assert.Equal(staysLow ? 2 : 4, before - TestColonies.In(match, hearth, StoreRole.InTray)[_coal]);
    }

    /// <summary>What a player is shown as warm is what the fire warms: less for a low fire in a Storm, but all of it until the Storm is there.</summary>
    [Fact]
    public void ThePlayerSeesTheGroundOfALowFireShrinkInTheStormAndNotBefore()
    {
        Match match = Begin();
        EntityId hearth = Fire(match, _farAway, coal: 10);
        Assert.True(TestMatches.Order(match, SideId.Cyan, MatchOrder.SetHearth(SideId.Cyan, hearth, burnsDouble: false)).Succeeded);
        KnownCover known = KnownCover.ForWarmth(match.Definitions, match.Settings)!;
        int calm = WarmCells();

        match.StageWeather(WeatherPhase.Omen, 100f);
        Assert.Equal(calm, WarmCells());
        match.StageWeather(WeatherPhase.Storm, 100f);
        Assert.InRange(WarmCells(), 1, calm - 1);

        int WarmCells()
        {
            Run(match, 1);
            known.Update(Observer.Observe(match, Viewer.Of(SideId.Cyan)), SideId.Cyan);
            return Enumerable.Range(0, known.Map.CellsX * known.Map.CellsZ).Count(cell => known.ShareAt(cell) > 0);
        }
    }

    [Fact]
    public void AKeyframeKeepsTheFiresAndHowColdEachBuildingIs()
    {
        Match match = Begin();
        Fire(match, _farAway, coal: 1);
        match.AddBuilding(SideId.Cyan, TestColonies.Sawmill, _farAway + new Vector3(0f, 0f, 6f));
        Run(match, 45);

        TestKeyframes.AssertPlaysOn(match, () => Begin(), played => Run(played, 45));
    }

    private static PlacementRejection Hint(Match match, Vector3 at) => PlacementPreview.Check(
        Observer.Observe(match, Viewer.Of(SideId.Cyan)), match.Definitions, match.Settings, SideId.Cyan, _farm, at).Rejection;

    private static Match Begin(DefinitionId? faction = null) => TestColonies.Begin(faction, world: TestColonies.LongFrost);

    private static EntityId Fire(Match match, Vector3 at, int coal)
    {
        EntityId hearth = match.AddBuilding(SideId.Cyan, _hearth, at);
        match.StageGoods(hearth, StoreRole.InTray, [new GoodAmount(_coal, coal)]);
        return hearth;
    }

    private static WarmthState WarmthOf(Match match, EntityId building) => match.GetBuilding(building).Warmth;

    private static void Run(Match match, int seconds) => TestMatches.RunTicks(match, seconds * TickRate.TicksPerSecond);
}
