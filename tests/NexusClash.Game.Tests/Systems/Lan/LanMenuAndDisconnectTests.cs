using System.Collections.Generic;
using GdUnit4;
using Godot;
using NexusClash.App;
using NexusClash.Data;
using NexusClash.Match;
using NexusClash.Systems.Construction;
using NexusClash.Systems.Lan;
using NexusClash.Tests.Shared;
using NexusClash.Ui.Screens;
using static GdUnit4.Assertions;
using NexusClash.Tools;

namespace NexusClash.Tests.Systems.Lan;

/// <summary>
/// Port of Unity's LanMenuAndDisconnectVerifier:
/// - Local LAN menu on Esc: cancels placement first, shows Resume & Leave Match (no Restart),
///   does NOT freeze Engine.TimeScale, blocks F3 debug menu, sets IsOverlayActive
/// - Leave Match asks for confirmation (it counts as a Surrender), then shuts down LanSession and returns to TitleScene
/// - Disconnect before result ends match as MatchResult.Interrupted with distinct screen (Esc ignored)
/// - Disconnect after HQ result does NOT overwrite Victory/Defeat
/// - Solo pause (Engine.TimeScale = 0, Restart + Quit confirmation) remains intact
/// </summary>
[TestSuite]
public sealed class LanMenuAndDisconnectTests
{
    [TestCase]
    [RequireGodotRuntime]
    public void LanLocalMenuEscPriorityNonPausingAndLeaveMatch()
    {
        ushort port = LanTestHelper.FreePort();
        Node3D? hostRoot = null;
        try
        {
            LanSession session = LanSession.From(null)!;
            AssertThat(session.StartHost(port)).IsTrue();

            NavSceneRoot nav = UiTestHelper.CreateMatchScene(out hostRoot);
            BuildingPlacementController placement = nav.Arena!.PlacementController;
            MatchFlowController? flow = nav.MatchFlow;

            // 1. Esc cancels placement first
            placement.BeginPlacement(BuildingIds.WoodStation);
            AssertThat(placement.IsPlacing).IsTrue();
            flow!.HandleEscapePressed();
            AssertThat(placement.IsPlacing).IsFalse();
            AssertThat(flow.CurrentScreen).IsEqual(MatchFlowScreen.Playing);
            AssertThat(Engine.TimeScale).IsEqual(1.0);

            // 2. Esc opens local LAN menu without freezing time
            flow.HandleEscapePressed();
            AssertThat(flow.CurrentScreen).IsEqual(MatchFlowScreen.Paused);
            AssertThat(flow.IsPauseScreenVisible).IsTrue();
            AssertThat(MatchFlowController.IsOverlayActiveIn(flow)).IsTrue();
            AssertThat(Engine.TimeScale).IsEqual(1.0);
            AssertThat(flow.PauseResumeButton!.Text).IsEqual("Resume");
            AssertThat(flow.PauseRestartButton!.Visible).IsFalse();
            AssertThat(flow.PauseQuitButton!.Text).IsEqual("Leave Match");

            flow.RequestRestart();
            AssertThat(flow.IsConfirmVisible).IsFalse();

            // 3. Resume closes LAN menu
            flow.PauseResumeButton.EmitSignal(BaseButton.SignalName.Pressed);
            AssertThat(flow.CurrentScreen).IsEqual(MatchFlowScreen.Playing);
            AssertThat(Engine.TimeScale).IsEqual(1.0);

            // 4. Leave Match asks for confirmation, then shuts down session and loads TitleScene
            flow.HandleEscapePressed();
            List<string> loads = new();
            SceneRoutes.SceneChanger = loads.Add;
            flow.PauseQuitButton.EmitSignal(BaseButton.SignalName.Pressed);
            AssertThat(loads.Count).IsEqual(0);
            AssertThat(flow.ConfirmHeading!.Text).IsEqual("Leave match?");
            flow.ConfirmActionButton!.EmitSignal(BaseButton.SignalName.Pressed);
            AssertThat(loads.Count).IsEqual(1);
            AssertThat(loads[0]).IsEqual(SceneRoutes.TitleSceneName);
            AssertThat(session.Mode).IsEqual(NetworkRole.Solo);
            AssertThat(session.Phase).IsEqual(LanSessionPhase.Idle);
        }
        finally
        {
            LanTestHelper.CleanupLanAndUi(hostRoot);
        }
    }

    [TestCase]
    [RequireGodotRuntime]
    public void GuestInterruptedWhenTheHostDropsAndReturnsToTitle()
    {
        // Only the Host leaving interrupts a match (ADR 0010): a Guest dropping surrenders its Seat.
        foreach (bool hostLeavesCleanly in new[] { true, false })
        {
            Node3D? hostRoot = null;
            try
            {
                LanSession session = LanSession.From(null)!;
                NavSceneRoot nav = LanTestHelper.CreateLanMatchScene(NetworkRole.LanGuest, out hostRoot);
                MatchController match = nav.Arena!.MatchController;
                MatchFlowController? flow = nav.MatchFlow;

                LanSession partnerHost = LanTestHelper.Partners[0];
                string reason = hostLeavesCleanly ? "Host left the match." : "Connection to Host lost.";
                if (hostLeavesCleanly)
                {
                    partnerHost.LeaveMatch();
                }
                else
                {
                    partnerHost.ShutdownSession(silent: true);
                }

                AssertThat(LanTestHelper.PumpLoopback(() => match.HasMatchEnded)).IsTrue();

                AssertThat(match.HasMatchEnded).IsTrue();
                AssertThat(match.Result).IsEqual(MatchResult.Interrupted);
                AssertThat(match.InterruptedReason).IsEqual(reason);
                AssertThat(flow!.CurrentScreen).IsEqual(MatchFlowScreen.Interrupted);
                AssertThat(flow.IsInterruptedScreenVisible).IsTrue();
                AssertThat(flow.IsVictoryScreenVisible).IsFalse();
                AssertThat(flow.IsDefeatScreenVisible).IsFalse();
                AssertThat(flow.InterruptedHeading!.Text).IsEqual("Match Interrupted");
                AssertThat(flow.InterruptedDetail!.Text).Contains(reason);
                AssertThat(flow.InterruptedReturnButton!.Text).IsEqual("Return to Title");

                // Esc must NOT dismiss Interrupted screen
                flow.HandleEscapePressed();
                AssertThat(flow.CurrentScreen).IsEqual(MatchFlowScreen.Interrupted);

                List<string> loads = new();
                SceneRoutes.SceneChanger = loads.Add;
                flow.InterruptedReturnButton.EmitSignal(BaseButton.SignalName.Pressed);
                AssertThat(loads.Count).IsEqual(1);
                AssertThat(loads[0]).IsEqual(SceneRoutes.TitleSceneName);
                AssertThat(session.Mode).IsEqual(NetworkRole.Solo);
                AssertThat(session.Phase).IsEqual(LanSessionPhase.Idle);
            }
            finally
            {
                LanTestHelper.CleanupLanAndUi(hostRoot);
            }
        }
    }

    [TestCase]
    [RequireGodotRuntime]
    public void DisconnectAfterHqResultDoesNotOverwriteVictory()
    {
        Node3D? hostRoot = null;
        try
        {
            LanSession session = LanSession.From(null)!;
            NavSceneRoot nav = LanTestHelper.CreateLanMatchScene(NetworkRole.LanHost, out hostRoot);
            MatchController match = nav.Arena!.MatchController;
            MatchFlowController? flow = nav.MatchFlow;

            MatchStaging.Destroy(match.OrangeHq!);
            AssertThat(match.Result).IsEqual(MatchResult.Victory);
            AssertThat(flow!.CurrentScreen).IsEqual(MatchFlowScreen.Victory);

            LanTestHelper.Partners[0].ShutdownSession(silent: true);
            AssertThat(LanTestHelper.PumpLoopback(() => session.GuestCount == 0)).IsTrue();
            AssertThat(match.Result).IsEqual(MatchResult.Victory);
            AssertThat(flow.CurrentScreen).IsEqual(MatchFlowScreen.Victory);
            AssertThat(flow.IsInterruptedScreenVisible).IsFalse();
        }
        finally
        {
            LanTestHelper.CleanupLanAndUi(hostRoot);
        }
    }
}
