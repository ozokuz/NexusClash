using System;
using System.Linq;
using GdUnit4;
using Godot;
using NexusClash.App;
using NexusClash.Match;
using NexusClash.Simulation;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Victory;
using NexusClash.Systems.Lan;
using NexusClash.Tests.Shared;
using NexusClash.Tools;
using NexusClash.Ui.Screens;
using static GdUnit4.Assertions;

namespace NexusClash.Tests.Systems.Lan;

/// <summary>A Host and a Guest who play different Factions over LAN, from Match setup's settings to the result.</summary>
[TestSuite]
[RequireGodotRuntime]
public sealed class LanFactionTests
{
    private static readonly DefinitionId[] _clankersBuildings =
    [
        BuildingIds.WoodStation, BuildingIds.OreStation, BuildingIds.CrystalStation, BuildingIds.MetalFactory,
        BuildingIds.RobotFactory, BuildingIds.MunitionsFactory, BuildingIds.Turret, BuildingIds.Hq,
    ];

    private Node3D? _sceneHost;
    private IDisposable? _secondFaction;

    [BeforeTest]
    public void SetUp() => _secondFaction = SecondFaction.Install();

    [AfterTest]
    public void TearDown()
    {
        LanTestHelper.CleanupLanAndUi(_sceneHost);
        _sceneHost = null;
        SceneRoutes.SceneChanger = null;
        TestSceneRoutes.Reset();
        _secondFaction?.Dispose();
    }

    private NavSceneRoot Play(NetworkRole role)
    {
        LanTestHelper.CleanupLanAndUi(_sceneHost);
        MatchSettings settings = MatchSettings.Default with
        {
            Seats = MatchSeats.HostVsGuest,
            Factions = [SecondFaction.Clankers, SecondFaction.Homesteaders],
        };
        NavSceneRoot nav = LanTestHelper.CreateLanMatchScene(role, out Node3D created, settings, SideId.Orange);
        _sceneHost = created;
        return nav;
    }

    private static DefinitionId[] BuildBarOf(NavSceneRoot nav) => [.. nav.Hud!.BuildBar.Cards.Select(card => card.Type)];

    [TestCase]
    public void HostAndGuestEachSeeTheirOwnBuildBarAndTheMatchEndsForBoth()
    {
        NavSceneRoot host = Play(NetworkRole.LanHost);
        MatchController hostMatch = host.MatchController;
        AssertThat(BuildBarOf(host)).IsEqual(_clankersBuildings);
        hostMatch.RunTicks(30);
        AssertThat(TestRobots.Of(hostMatch, SideId.Orange).Select(robot => robot.Definition).ToArray())
            .IsEqual(new[] { SecondFaction.Hauler, SecondFaction.Hauler, SecondFaction.Hauler });
        byte[] running = LanTestHelper.SerializeLastTickForGuest(hostMatch);
        hostMatch.Surrender(SideId.Cyan);
        AssertThat(host.MatchFlow!.CurrentScreen).IsEqual(MatchFlowScreen.Defeat);
        byte[] ended = LanTestHelper.SerializeLastTickForGuest(hostMatch);

        NavSceneRoot guest = Play(NetworkRole.LanGuest);
        MatchController guestMatch = guest.MatchController;
        LanTestHelper.ApplySerializedSnapshot(guestMatch.LanSync!, running);
        AssertThat(BuildBarOf(guest)).IsEqual(SecondFaction.Buildings);
        AssertThat(guest.Hud!.StockpileBar.IsShown(ShippedGoods.Ammo)).IsFalse();
        AssertThat(guestMatch.LastView!.SideOf(SideId.Orange)!.Faction).IsEqual(SecondFaction.Homesteaders);
        AssertThat(guestMatch.GetRobots(SideId.Orange).Count).IsEqual(3);

        LanTestHelper.ApplySerializedSnapshot(guestMatch.LanSync!, ended);
        AssertThat(guestMatch.Result).IsEqual(MatchResult.Victory);
        AssertThat(guest.MatchFlow!.CurrentScreen).IsEqual(MatchFlowScreen.Victory);
    }
}
