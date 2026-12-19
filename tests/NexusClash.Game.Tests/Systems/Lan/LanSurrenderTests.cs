using System.Collections.Generic;
using GdUnit4;
using Godot;
using NexusClash.App;
using NexusClash.Match;
using NexusClash.Simulation;
using NexusClash.Systems.Lan;
using NexusClash.Tests.Shared;
using NexusClash.Ui.Kit;
using NexusClash.Ui.Screens;
using static GdUnit4.Assertions;
using NexusClash.Simulation.Victory;

namespace NexusClash.Tests.Systems.Lan;

/// <summary>
/// Surrender in a LAN match: the Host applies it and broadcasts the result with its reason, the
/// Guest's Surrender is a command to the Host, the pause menu keeps the simulation running, and
/// mid-match Quit to title counts as a Surrender while an unexpected disconnect stays Interrupted.
/// </summary>
[TestSuite]
public sealed class LanSurrenderTests
{
    [TestCase]
    [RequireGodotRuntime]
    public void HostSurrenderGivesHostDefeatAndGuestVictoryWithReason()
    {
        Node3D? hostRoot = null;
        Node3D? guestRoot = null;
        try
        {
            NavSceneRoot hostNav = LanTestHelper.CreateLanMatchScene(NetworkRole.LanHost, out hostRoot);
            MatchController hostMatch = hostNav.Arena!.MatchController;
            LanMatchSync hostSync = hostMatch.LanSync!;
            MatchFlowController hostFlow = hostNav.MatchFlow!;

            hostFlow.PauseMatch();
            AssertThat(Engine.TimeScale).IsEqual(1.0);
            AssertThat(hostFlow.PauseSurrenderButton!.Visible).IsTrue();
            hostFlow.PauseSurrenderButton.InvokeClick();
            hostMatch.RunTicks(1);
            AssertThat(hostFlow.IsConfirmVisible).IsTrue();
            AssertThat(hostFlow.ConfirmHeading!.Text).IsEqual("Surrender?");
            AssertThat(Engine.TimeScale).IsEqual(1.0);
            hostFlow.ConfirmActionButton!.InvokeClick();

            AssertThat(hostMatch.Result).IsEqual(MatchResult.Defeat);
            AssertThat(hostFlow.CurrentScreen).IsEqual(MatchFlowScreen.Defeat);
            AssertThat(hostFlow.DefeatReasonText!.Text).IsEqual("Cyan surrendered");
            AssertThat(hostSync.MatchResultsSentToGuest).IsEqual(1);
            byte[] resultBytes = hostSync.LastSentMatchResult;

            LanTestHelper.CleanupLanAndUi(hostRoot);
            hostRoot = null;

            NavSceneRoot guestNav = LanTestHelper.CreateLanMatchScene(NetworkRole.LanGuest, out guestRoot);
            MatchController guestMatch = guestNav.Arena!.MatchController;
            MatchFlowController guestFlow = guestNav.MatchFlow!;
            LanTestHelper.ApplySerializedMatchResult(guestMatch.LanSync!, resultBytes);

            AssertThat(guestMatch.Result).IsEqual(MatchResult.Victory);
            AssertThat(guestMatch.EndReason).IsEqual(MatchEndReason.Surrendered);
            AssertThat(guestFlow.CurrentScreen).IsEqual(MatchFlowScreen.Victory);
            AssertThat(guestFlow.VictoryReasonText!.Text).IsEqual("Cyan surrendered");
        }
        finally
        {
            LanTestHelper.CleanupLanAndUi(hostRoot);
            LanTestHelper.CleanupLanAndUi(guestRoot);
        }
    }

    [TestCase]
    [RequireGodotRuntime]
    public void GuestSurrenderIsACommandTheHostAppliesAndBroadcasts()
    {
        Node3D? hostRoot = null;
        Node3D? guestRoot = null;
        try
        {
            NavSceneRoot guestNav = LanTestHelper.CreateLanMatchScene(NetworkRole.LanGuest, out guestRoot);
            MatchController guestMatch = guestNav.Arena!.MatchController;
            LanMatchSync guestSync = guestMatch.LanSync!;
            MatchFlowController guestFlow = guestNav.MatchFlow!;

            guestFlow.PauseMatch();
            guestFlow.PauseSurrenderButton!.InvokeClick();
            guestFlow.ConfirmActionButton!.InvokeClick();

            // The Guest waits for the Host's result instead of ending the match itself.
            AssertThat(guestSync.SurrendersSentToHost).IsEqual(1);
            AssertThat(guestMatch.HasMatchEnded).IsFalse();

            LanTestHelper.CleanupLanAndUi(guestRoot);
            guestRoot = null;

            NavSceneRoot hostNav = LanTestHelper.CreateLanMatchScene(NetworkRole.LanHost, out hostRoot);
            MatchController hostMatch = hostNav.Arena!.MatchController;
            LanMatchSync hostSync = hostMatch.LanSync!;
            MatchFlowController hostFlow = hostNav.MatchFlow!;

            hostSync.ApplySurrenderFromGuest(SideId.Orange);
            AssertThat(hostMatch.Result).IsEqual(MatchResult.Victory);
            AssertThat(hostFlow.VictoryReasonText!.Text).IsEqual("Orange surrendered");
            AssertThat(hostSync.MatchResultsSentToGuest).IsEqual(1);
            byte[] resultBytes = hostSync.LastSentMatchResult;

            LanTestHelper.CleanupLanAndUi(hostRoot);
            hostRoot = null;

            guestNav = LanTestHelper.CreateLanMatchScene(NetworkRole.LanGuest, out guestRoot);
            guestMatch = guestNav.Arena!.MatchController;
            LanTestHelper.ApplySerializedMatchResult(guestMatch.LanSync!, resultBytes);
            AssertThat(guestMatch.Result).IsEqual(MatchResult.Defeat);
            AssertThat(guestNav.MatchFlow!.DefeatReasonText!.Text).IsEqual("Orange surrendered");
        }
        finally
        {
            LanTestHelper.CleanupLanAndUi(hostRoot);
            LanTestHelper.CleanupLanAndUi(guestRoot);
        }
    }

    [TestCase]
    [RequireGodotRuntime]
    public void LanQuitToTitleMidMatchConfirmsAndCountsAsSurrender()
    {
        foreach (bool asHost in new[] { true, false })
        {
            Node3D? root = null;
            try
            {
                NavSceneRoot nav = LanTestHelper.CreateLanMatchScene(asHost ? NetworkRole.LanHost : NetworkRole.LanGuest, out root);
                MatchController match = nav.Arena!.MatchController;
                LanMatchSync sync = match.LanSync!;
                MatchFlowController flow = nav.MatchFlow!;
                LanSession session = LanSession.From(root)!;
                List<string> loads = new();
                SceneRoutes.SetLoaderForTesting(loads.Add);

                flow.PauseMatch();
                flow.PauseQuitButton!.InvokeClick();
                match.RunTicks(1);
                AssertThat(loads.Count).IsEqual(0);
                AssertThat(flow.IsConfirmVisible).IsTrue();
                AssertThat(flow.ConfirmDetail!.Text).Contains("Surrender");

                flow.ConfirmActionButton!.InvokeClick();
                match.RunTicks(1);
                if (asHost)
                {
                    AssertThat(match.Result).IsEqual(MatchResult.Defeat);
                    AssertThat(match.EndReason).IsEqual(MatchEndReason.Surrendered);
                    AssertThat(sync.MatchResultsSentToGuest).IsEqual(1);
                }
                else
                {
                    AssertThat(sync.SurrendersSentToHost).IsEqual(1);
                }

                AssertThat(loads).ContainsExactly(new[] { SceneRoutes.TitleSceneName });
                AssertThat(session.Mode).IsEqual(NetworkRole.Solo);
            }
            finally
            {
                SceneRoutes.SetLoaderForTesting(null);
                LanTestHelper.CleanupLanAndUi(root);
            }
        }
    }

    [TestCase]
    [RequireGodotRuntime]
    public void GuestLeavingAfterSurrenderGivesHostVictoryNotInterrupted()
    {
        Node3D? hostRoot = null;
        try
        {
            NavSceneRoot hostNav = LanTestHelper.CreateLanMatchScene(NetworkRole.LanHost, out hostRoot);
            MatchController hostMatch = hostNav.Arena!.MatchController;
            LanSession session = LanSession.From(hostRoot)!;

            // The Guest's mid-match Quit to title: Surrender arrives first, then the departure.
            hostMatch.LanSync!.ApplySurrenderFromGuest(SideId.Orange);
            session.SimulateConnectionInterruptedForTesting("Guest left the match.");

            AssertThat(hostMatch.Result).IsEqual(MatchResult.Victory);
            AssertThat(hostNav.MatchFlow!.CurrentScreen).IsEqual(MatchFlowScreen.Victory);
            AssertThat(hostNav.MatchFlow.IsInterruptedScreenVisible).IsFalse();
        }
        finally
        {
            LanTestHelper.CleanupLanAndUi(hostRoot);
        }
    }
}
