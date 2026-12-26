using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using NexusClash.Simulation.Buildings;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Goods;
using NexusClash.Simulation.Matches;
using NexusClash.Simulation.Orders;
using NexusClash.Simulation.Power;
using NexusClash.Simulation.Tests.Shared;
using NexusClash.Simulation.Views;
using NexusClash.Simulation.Weather;
using Xunit;

namespace NexusClash.Simulation.Tests.Research;

/// <summary>What drives the buildings close to it without any wires (<see cref="DriveRecord"/>): the Great Wheel and the Boiler House.</summary>
public sealed class DriveTests
{
    private static readonly DefinitionId _wheel = new("great_wheel");
    private static readonly DefinitionId _boiler = new("boiler_house");
    private static readonly DefinitionId _water = new("water");
    private static readonly Vector3 _place = new(0.5f, 0f, 12.5f);

    /// <summary>The places of four Sawmills that touch a wheel at <see cref="_place"/>.</summary>
    private static readonly Vector3[] _around = [new(-3f, 0f, 12f), new(4f, 0f, 12f), new(0f, 0f, 9f), new(0f, 0f, 16f)];

    [Fact]
    public void AWheelDrivesThreeBuildingsThatTouchItUntilItIsLocked()
    {
        Match match = TestColonies.Begin();
        EntityId wheel = match.AddBuilding(SideId.Cyan, _wheel, _place);
        EntityId[] mills = [.. _around.Select(at => match.AddBuilding(SideId.Cyan, TestColonies.Sawmill, at))];
        TestMatches.RunTicks(match, 1);
        Assert.Equal(3, mills.Count(mill => match.GetBuilding(mill).Power.Share == PowerState.Full));

        Assert.Equal(OrderRejection.None, Lock(match, wheel, true));
        Assert.Equal(OrderRejection.AlreadySet, Lock(match, wheel, true));
        TestMatches.RunTicks(match, 1);
        Assert.All(mills, mill => Assert.Equal(0, match.GetBuilding(mill).Power.Share));

        Assert.Equal(OrderRejection.NothingToSet, Lock(match, mills[0], true));
    }

    /// <summary>The answer to a Storm is to lock it, which costs what it drives.</summary>
    [Fact]
    public void InAStormAnUnlockedWheelBreaksItselfAndWhatItTouches()
    {
        Match match = TestColonies.Begin();
        EntityId wild = match.AddBuilding(SideId.Cyan, _wheel, _place);
        EntityId mill = match.AddBuilding(SideId.Cyan, TestColonies.Sawmill, _around[0]);
        EntityId locked = match.AddBuilding(SideId.Cyan, _wheel, _place + new Vector3(20f, 0f, 0f));
        Lock(match, locked, true);
        TestResearch.Run(match, 10);
        Assert.Equal(match.GetBuilding(wild).MaxHp, match.GetBuilding(wild).Hp);

        match.StageWeather(WeatherPhase.Storm);
        List<TickEvent> events = [];
        TestMatches.RunUntil(match, () => false, 10f, events);
        Assert.Equal(wild, Assert.Single(events.OfType<DriveInDanger>()).Building);
        Assert.True(match.GetBuilding(wild).Hp < match.GetBuilding(wild).MaxHp);
        Assert.True(match.GetBuilding(mill).Hp < match.GetBuilding(mill).MaxHp);
        Assert.False(ShownTo(match, SideId.Cyan, locked).KnowHow!.RunsWild);
        int hp = match.GetBuilding(wild).Hp;
        Lock(match, wild, true);
        TestResearch.Run(match, 10);
        Assert.Equal(hp, match.GetBuilding(wild).Hp);
    }

    [Fact]
    public void AWheelNeedsWaterWindOrSteamToTurnIt()
    {
        Match match = TestColonies.Begin();
        match.StageTechnologies(SideId.Cyan, [new("wind_and_water")]);
        match.AddDeposit(_water, new Vector3(4f, 0f, 12f), 100);
        Assert.Equal(PlacementRejection.NeedsDriveSpot, PreviewAt(match, new Vector3(-12.5f, 0f, 12.5f)));
        Assert.Equal(OrderRejection.NeedsDriveSpot, TestMatches.Place(match, SideId.Cyan, _wheel, new Vector3(-12.5f, 0f, 12.5f)).Rejection);

        Assert.Equal(PlacementRejection.None, PreviewAt(match, _place));
        EntityId wheel = TestColonies.Construct(match, _wheel, _place, TestColonies.WorkersOf(match));
        Assert.Equal(DriveSpot.Water, ShownTo(match, SideId.Cyan, wheel).KnowHow!.Spot);
    }

    /// <summary>It drives by fire, not by people, and in the red what it drives works twice as fast.</summary>
    [Fact]
    public void ABoilerInTheRedDrivesTwiceAsFastUntilItCracks()
    {
        // One that cracks after its first minute there.
        Match match = TestColonies.BeginWith(all => all.With(buildings: [.. all.Buildings.Select(building => building.Power?.Drive?.Pressure is PressureRecord pressure
            ? building with { Power = building.Power with { Drive = building.Power.Drive with { Pressure = pressure with { CracksPerMille = 1000 } } } } : building)]));
        EntityId boiler = match.AddBuilding(SideId.Cyan, _boiler, _place);
        EntityId mill = match.AddBuilding(SideId.Cyan, TestColonies.Sawmill, new Vector3(-6f, 0f, 12f));
        TestColonies.Crew(match, mill);
        TestResearch.Run(match, 2);
        Assert.Equal(0, match.GetBuilding(mill).Power.Share);
        match.StageGoods(boiler, StoreRole.InTray, [new GoodAmount(new("coal"), 6)]);
        TestResearch.Run(match, 30);
        PressureView green = ShownTo(match, SideId.Cyan, boiler).KnowHow!.Pressure!;
        float speed = match.WorkSpeedOf(match.GetBuilding(mill));
        Assert.False(green.IsRed);
        Assert.Equal(PowerState.Full, match.GetBuilding(mill).Power.Share);

        Assert.Equal(OrderRejection.None, TestResearch.Give(match, MatchOrder.SetPressure(SideId.Cyan, boiler, true)));
        TestMatches.RunTicks(match, 1);
        Assert.Equal((true, false), (ShownTo(match, SideId.Cyan, boiler).KnowHow!.Pressure!.WantsRed, ShownTo(match, SideId.Orange, boiler).KnowHow!.Pressure!.WantsRed));
        Assert.True(TestMatches.RunUntil(match, () => ShownTo(match, SideId.Cyan, boiler).KnowHow!.Pressure!.IsRed, 60f));
        TestMatches.RunTicks(match, 1);
        Assert.Equal(speed * 2f, match.WorkSpeedOf(match.GetBuilding(mill)), 3);
        Assert.True(TestMatches.RunUntil(match, () => ShownTo(match, SideId.Cyan, boiler).KnowHow!.Pressure!.HasCracked, 65f));
        int hp = match.GetBuilding(mill).Hp;
        Assert.True(TestMatches.RunUntil(match, () => !match.TryGetBuilding(boiler, out _), 20f));
        TestMatches.RunTicks(match, 1);
        Assert.True(match.GetBuilding(mill).Hp < hp);
        Assert.Equal(0, match.GetBuilding(mill).Power.Share);
    }

    private static OrderRejection Lock(Match match, EntityId wheel, bool isLocked) => TestResearch.Give(match, MatchOrder.LockDrive(SideId.Cyan, wheel, isLocked));

    private static BuildingView ShownTo(Match match, SideId side, EntityId building) => Observer.Observe(match, Viewer.Of(side)).Buildings.Single(each => each.Id == building);

    private static PlacementRejection PreviewAt(Match match, Vector3 position) =>
        PlacementPreview.Check(Observer.Observe(match, Viewer.Of(SideId.Cyan)), match.Definitions, match.Settings, SideId.Cyan, _wheel, position).Rejection;
}
