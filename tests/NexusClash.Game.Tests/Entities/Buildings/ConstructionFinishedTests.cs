using System.Linq;
using GdUnit4;
using Godot;
using NexusClash.App;
using NexusClash.Data;
using NexusClash.Entities.Buildings;
using NexusClash.Entities.Robots;
using NexusClash.Match;
using NexusClash.Simulation;
using NexusClash.Simulation.Matches;
using NexusClash.Simulation.Net;
using NexusClash.Simulation.Orders;
using NexusClash.Systems.Lan;
using NexusClash.Systems.Orders;
using NexusClash.Tests.Shared;
using NexusClash.World;
using static GdUnit4.Assertions;

namespace NexusClash.Tests.Entities.Buildings;

/// <summary>
/// A finished construction plays its Build cue from the match's <see cref="ConstructionFinished"/>
/// event, the same on the Host and a LAN Guest, and not for ticks a Replay seek skips over.
/// </summary>
[TestSuite]
[RequireGodotRuntime]
public sealed class ConstructionFinishedTests
{
    private const float MaxBuildSeconds = 60f;

    private Node3D? _root;

    [AfterTest]
    public void TearDown()
    {
        LanTestHelper.CleanupLanAndUi(_root);
        _root = null;
        TestSceneRoutes.Reset();
    }

    [TestCase]
    public void TheHostPlaysTheBuildCueWhenConstructionFinishesButNotDuringASeek()
    {
        NavSceneRoot nav = UiTestHelper.CreateMatchScene(out Node3D root);
        _root = root;
        MatchController match = nav.MatchController;
        match.SetBotEnabled(false);
        NexusClashAudio audio = nav.Audio!;
        Robot worker = match.GetRobots(SideId.Cyan).First(r => r.Type == RobotType.Worker);

        // A seek's fast-forward finishes the first site quietly.
        audio.ResetPlayCounts();
        Building skipped = UiTestHelper.PlacePlayerBuilding(match, BuildingType.WoodStation);
        RobotCommandService.IssueBuildOrder(worker, skipped);
        match.EffectsSuppressed = true;
        BuildUntilFinished(match, skipped);
        match.EffectsSuppressed = false;
        AssertThat(skipped.IsUnderConstruction).IsFalse();
        AssertThat(audio.GetPlayCount(AudioCue.Build)).IsEqual(0);

        Building watched = UiTestHelper.PlacePlayerBuilding(match, BuildingType.WoodStation);
        RobotCommandService.IssueBuildOrder(worker, watched);
        BuildUntilFinished(match, watched);
        AssertThat(watched.IsUnderConstruction).IsFalse();
        AssertThat(audio.GetPlayCount(AudioCue.Build)).IsEqual(1);
    }

    [TestCase]
    public void AGuestPlaysTheBuildCueWhenTheHostSaysItsConstructionFinished()
    {
        NavSceneRoot hostNav = LanTestHelper.CreateLanMatchScene(NetworkRole.LanHost, out Node3D hostRoot);
        _root = hostRoot;
        MatchController host = hostNav.Arena!.MatchController;
        Vector3 spot = LanTestHelper.FindValidBuildSpot(host, SideId.Orange, BuildingType.WoodStation,
            host.OrangeHq!.GlobalPosition + new Vector3(-6f, 0f, -2f));
        OrderOutcome placed = LanTestHelper.SubmitAsGuest(
            host, SideId.Orange, MatchOrder.PlaceBuilding(SideId.Orange, DefinitionIds.Of(BuildingType.WoodStation), spot.ToNumerics()));
        AssertThat(placed.Succeeded).IsTrue();
        EntityId id = placed.Created;
        Vector3 at = host.Simulation!.GetBuilding(id).Position.ToGodot();
        byte[] underConstruction = MatchSnapshot.Encode(host.LanSync!.BuildGuestView(), []);
        MatchStaging.FinishConstruction(host, id);
        byte[] finished = MatchSnapshot.Encode(
            host.LanSync.BuildGuestView(), [new ConstructionFinished(host.CurrentTick, SideId.Orange, at.ToNumerics(), id)]);
        LanTestHelper.CleanupLanAndUi(hostRoot);
        _root = null;

        NavSceneRoot guestNav = LanTestHelper.CreateLanMatchScene(NetworkRole.LanGuest, out Node3D guestRoot);
        _root = guestRoot;
        MatchController guest = guestNav.Arena!.MatchController;
        NexusClashAudio audio = guestNav.Audio!;
        LanTestHelper.ApplySerializedSnapshot(guest.LanSync!, underConstruction);
        AssertThat(guest.TryGetBuilding(id, out Building? shown)).IsTrue();
        AssertThat(shown!.IsUnderConstruction).IsTrue();
        audio.ResetPlayCounts();

        LanTestHelper.ApplySerializedSnapshot(guest.LanSync!, finished);
        AssertThat(shown.IsUnderConstruction).IsFalse();
        AssertThat(audio.GetPlayCount(AudioCue.Build)).IsEqual(1);
    }

    private static void BuildUntilFinished(MatchController match, Building site)
    {
        for (int tick = 0; tick < MaxBuildSeconds * TickRate.TicksPerSecond && site.IsUnderConstruction; tick++)
        {
            match.RunTicks(1);
        }
    }
}
