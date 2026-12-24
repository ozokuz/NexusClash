using GdUnit4;
using Godot;
using NexusClash.App;
using NexusClash.Tools;
using NexusClash.Data;
using NexusClash.Entities.Robots;
using NexusClash.Entities.Robots.CombatRobot;
using NexusClash.Match;
using NexusClash.Simulation;
using NexusClash.Simulation.Combat;
using NexusClash.Simulation.Matches;
using NexusClash.Systems.Lan;
using NexusClash.Tests.Shared;
using static GdUnit4.Assertions;

namespace NexusClash.Tests.Systems.Lan;

/// <summary>
/// A LAN Guest plays its combat feedback from the tick events in the Host's snapshot, once each:
/// a hit sounds once, and its Combat robot's stop note shows once.
/// </summary>
[TestSuite]
public sealed class LanGuestCombatFeedbackTests
{
    [TestCase]
    [RequireGodotRuntime]
    public void AGuestHearsEachHitOnceAndSeesEachStopNoteOnce()
    {
        Node3D? hostRoot = null;
        Node3D? guestRoot = null;
        NexusClashAudio? audio = null;
        try
        {
            NavSceneRoot hostNav = LanTestHelper.CreateLanMatchScene(NetworkRole.LanHost, out hostRoot);
            MatchController hostMatch = hostNav.Arena!.MatchController;
            Vector3 near = hostMatch.OrangeHq!.GlobalPosition + new Vector3(-5f, 0f, -5f);
            Robot orange = hostMatch.SpawnRobot(SideId.Orange, RobotIds.CombatRobot, near);
            Robot cyan = hostMatch.SpawnRobot(SideId.Cyan, RobotIds.CombatRobot, near + new Vector3(3f, 0f, 0f));
            hostMatch.FogOfWar!.RefreshVisibility();
            long tick = hostMatch.CurrentTick;
            System.Numerics.Vector3 at = orange.SimulationState!.Position;
            int hp = orange.SimulationState.Hp;
            byte[] snapshot = LanTestHelper.SerializeGuestSnapshot(hostMatch.LanSync!,
                new ShotFired(tick, SideId.Cyan, cyan.SimulationState!.Position, cyan.Id, orange.Id, at, true),
                new EntityDamaged(tick, SideId.Orange, at, orange.Id, cyan.Id, 1, hp - 1),
                new CombatStopped(tick, SideId.Orange, at, orange.Id, CombatStop.MagazineEmpty));
            LanTestHelper.CleanupLanAndUi(hostRoot);
            hostRoot = null;

            NavSceneRoot guestNav = LanTestHelper.CreateLanMatchScene(NetworkRole.LanGuest, out guestRoot);
            audio = guestNav.Audio!;
            // A clock far apart on every read, so the cue rate limit hides no second play.
            float now = 0f;
            audio.Clock = () => now += 10f;
            int hitsBefore = audio.GetPlayCount(AudioCue.Hit);
            LanTestHelper.ApplySerializedSnapshot(guestNav.Arena!.MatchController.LanSync!, snapshot);

            AssertThat(audio.GetPlayCount(AudioCue.Hit) - hitsBefore).IsEqual(1);
            AssertThat(guestNav.Hud!.Notice.Message).IsEqual(CombatRobotLogic.FormatStop(CombatStop.MagazineEmpty, weaponGood: null, rearmBuilding: null));
            AssertThat(guestNav.Hud.Notice.RepeatCount).IsEqual(0);
        }
        finally
        {
            if (audio != null)
            {
                audio.Clock = null;
            }

            LanTestHelper.CleanupLanAndUi(hostRoot);
            LanTestHelper.CleanupLanAndUi(guestRoot);
        }
    }
}
