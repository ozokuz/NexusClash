using System.Linq;
using System.Numerics;
using NexusClash.Simulation.Buildings;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Matches;
using NexusClash.Simulation.Orders;
using NexusClash.Simulation.Roads;
using NexusClash.Simulation.Tests.Shared;
using NexusClash.Simulation.Units;
using NexusClash.Simulation.Views;
using Xunit;

namespace NexusClash.Simulation.Tests.Wrecks;

/// <summary>What happens to whatever is in a ring when its Deposit comes down.</summary>
public sealed class LandingTests
{
    private static readonly Vector3 _spot = new(6f, 0f, 0f);

    /// <summary>They were warned: who stands there leaves by itself, and who was told to go there after that is under it.</summary>
    [Fact]
    public void WhoStandsInTheRingStepsOutAndWhoStaysOutIsUnharmed()
    {
        Match match = TestWrecks.Begin();
        EntityId idle = match.SpawnUnit(SideId.Cyan, TestColonies.WorkerOf(match), _spot);
        EntityId beside = match.SpawnUnit(SideId.Cyan, TestColonies.WorkerOf(match), _spot + new Vector3(0f, 0f, 3f));
        match.StageComing(0, _spot, 5f);

        DepositCame came = TestWrecks.RunToLanding(match);

        Assert.False(came.Deposit.IsNone);
        Assert.All([idle, beside], id => Assert.True(match.GetUnit(id) is { IsAlive: true } unit && unit.Hp == unit.MaxHp));
        Assert.Null(match.FindGoodsError());
    }

    [Fact]
    public void ABuildingUnderItIsFlattenedButItsCrewGetsOut()
    {
        Match match = TestWrecks.Begin();
        EntityId sawmill = match.AddBuilding(SideId.Cyan, TestColonies.Sawmill, _spot);
        EntityId[] crew = TestColonies.Crew(match, sawmill);
        match.StageComing(0, _spot, 2f);

        DepositCame came = TestWrecks.RunToLanding(match);

        Assert.False(match.TryGetBuilding(sawmill, out BuildingState? standing) && standing.IsAlive);
        Assert.False(came.Deposit.IsNone);
        Assert.All(crew, id => Assert.True(match.TryGetUnit(id, out UnitState? unit) && unit.IsAlive));
        Assert.Null(match.FindGoodsError());
    }

    /// <summary>What a blow doesn't flatten breaks it: only what tearing it would give lies there then.</summary>
    [Fact]
    public void ItBreaksUpOnWhatStillStands()
    {
        Match match = TestWrecks.Begin(TestWrecks.Rules with { Impact = new ImpactRecord(100, 40, 3) });
        EntityId depot = match.AddBuilding(SideId.Cyan, TestColonies.Depot, _spot);
        int before = match.GetBuilding(depot).Hp;
        match.StageComing(0, _spot, 2f);

        DepositCame came = TestWrecks.RunToLanding(match);

        Assert.True(came.Deposit.IsNone);
        Assert.InRange(match.GetBuilding(depot).Hp, 1, before - 1);
        Assert.Equal(TestWrecks.Held / 2, TestWildlife.OnGround(match, ShippedGoods.Crystal));
        Assert.Null(match.FindGoodsError());
    }

    /// <summary>Only the road under it is lost, and it lies there as anywhere else.</summary>
    [Fact]
    public void TheRoadUnderItIsTornUp()
    {
        Match match = TestWrecks.Begin(faction: TestFactions.Clankers);
        Vector3 under = new(6.5f, 0f, 0.5f);
        Vector3 beyond = new(6.5f, 0f, 9.5f);
        TestRoads.Lay(match, RoadKind.Dirt, under with { Z = -9.5f }, beyond);
        Assert.Equal(RoadKind.Dirt, TestRoads.At(match, under).Kind);
        match.StageComing(0, _spot, 2f);

        DepositCame came = TestWrecks.RunToLanding(match);

        Assert.False(came.Deposit.IsNone);
        Assert.Equal(RoadKind.None, TestRoads.At(match, under).Kind);
        Assert.Equal(RoadKind.Dirt, TestRoads.At(match, beyond).Kind);
    }

    /// <summary>None is ever announced there. A test can, and even then no HQ is harmed.</summary>
    [Fact]
    public void OverAnHqItBurnsUp()
    {
        Match match = TestWrecks.Begin();
        BuildingState hq = match.GetBuilding(TestColonies.HqOf(match));
        int before = hq.Hp;
        match.StageComing(0, hq.Position, 1f);

        Assert.True(TestWrecks.RunToLanding(match).Deposit.IsNone);
        Assert.Equal(before, hq.Hp);
        Assert.Equal(0, TestWildlife.OnGround(match, ShippedGoods.Crystal));
    }

    /// <summary>The placement says so before, and that is all.</summary>
    [Fact]
    public void WhoBuildsInARingTheyKnowOfDoesSoAtTheirOwnRisk()
    {
        Match match = TestWrecks.Begin();
        match.StageComing(0, _spot, 5f);

        BuildPlacement place = match.BuildGrid.Near(match.Definitions.GetBuilding(TestColonies.Depot), _spot);
        PlacementCheck check = match.CheckPlacement(SideId.Cyan, TestColonies.Depot, place);
        Assert.True(check is { IsValid: true, IsInRing: true });
        Assert.Equal(check.IsInRing, PlacementPreview.Check(Observer.Observe(match, Viewer.Of(SideId.Cyan)), match.Definitions, match.Settings, SideId.Cyan, TestColonies.Depot, place).IsInRing);
        EntityId depot = match.AddBuilding(SideId.Cyan, TestColonies.Depot, _spot);

        Assert.False(TestWrecks.RunToLanding(match).Deposit.IsNone);
        Assert.False(match.TryGetBuilding(depot, out BuildingState? standing) && standing.IsAlive);
    }
}
