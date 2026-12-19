using System.Collections.Generic;
using GdUnit4;
using Godot;
using NexusClash.App;
using NexusClash.Match;
using NexusClash.Simulation;
using NexusClash.Tests.Shared;
using NexusClash.Ui.Kit;
using NexusClash.Ui.Screens;
using static GdUnit4.Assertions;
using NexusClash.Simulation.Victory;

namespace NexusClash.Tests.Ui.Screens;

/// <summary>
/// Solo Surrender from the pause menu: it always asks for confirmation, ends the match as a
/// Defeat with the surrender reason, and the result screens state why the match ended.
/// </summary>
[TestSuite]
public sealed class SurrenderTests
{
    [TestCase]
    [RequireGodotRuntime]
    public void SoloSurrenderAsksForConfirmationThenShowsDefeatWithReason()
    {
        NavSceneRoot nav = UiTestHelper.CreateMatchScene(out Node3D host);
        try
        {
            MatchController match = nav.Arena!.MatchController;
            MatchFlowController flow = nav.MatchFlow!;

            flow.PauseMatch();
            AssertThat(flow.PauseSurrenderButton!.Visible).IsTrue();

            flow.PauseSurrenderButton.InvokeClick();
            AssertThat(flow.IsConfirmVisible).IsTrue();
            AssertThat(flow.PendingConfirm).IsEqual(MatchFlowConfirm.Surrender);
            AssertThat(flow.ConfirmHeading!.Text).IsEqual("Surrender?");
            AssertThat(flow.ConfirmActionButton!.Text).IsEqual("Surrender");

            flow.ConfirmCancelButton!.InvokeClick();
            AssertThat(flow.IsConfirmVisible).IsFalse();
            AssertThat(match.HasMatchEnded).IsFalse();
            AssertThat(flow.IsPaused).IsTrue();

            flow.PauseSurrenderButton.InvokeClick();
            flow.ConfirmActionButton.InvokeClick();

            AssertThat(match.Result).IsEqual(MatchResult.Defeat);
            AssertThat(match.WinningSide).IsEqual(SideId.Orange);
            AssertThat(match.EndReason).IsEqual(MatchEndReason.Surrendered);
            AssertThat(flow.CurrentScreen).IsEqual(MatchFlowScreen.Defeat);
            AssertThat(flow.DefeatReasonText!.Text).IsEqual("Cyan surrendered");
        }
        finally
        {
            UiTestHelper.CleanupUiSingletonsAndHost(host);
        }
    }

    [TestCase]
    [RequireGodotRuntime]
    public void HqDestroyedVictoryStatesTheReason()
    {
        NavSceneRoot nav = UiTestHelper.CreateMatchScene(out Node3D host);
        try
        {
            MatchController match = nav.Arena!.MatchController;
            MatchFlowController flow = nav.MatchFlow!;

            match.OrangeHq!.TakeDamage(match.OrangeHq.CurrentHp);

            AssertThat(match.Result).IsEqual(MatchResult.Victory);
            AssertThat(match.EndReason).IsEqual(MatchEndReason.HqDestroyed);
            AssertThat(flow.VictoryReasonText!.Text).IsEqual("HQ destroyed");
        }
        finally
        {
            UiTestHelper.CleanupUiSingletonsAndHost(host);
        }
    }

    [TestCase]
    [RequireGodotRuntime]
    public void SoloRestartAndQuitToTitleKeepWorking()
    {
        NavSceneRoot nav = UiTestHelper.CreateMatchScene(out Node3D host);
        try
        {
            MatchFlowController flow = nav.MatchFlow!;
            List<string> loads = new();
            SceneRoutes.SetLoaderForTesting(loads.Add);

            flow.PauseMatch();
            flow.PauseQuitButton!.InvokeClick();
            AssertThat(flow.ConfirmHeading!.Text).IsEqual("Quit to title?");
            flow.ConfirmActionButton!.InvokeClick();
            AssertThat(loads).ContainsExactly(new[] { SceneRoutes.TitleSceneName });
            AssertThat(nav.Arena!.MatchController.HasMatchEnded).IsFalse();
        }
        finally
        {
            SceneRoutes.SetLoaderForTesting(null);
            UiTestHelper.CleanupUiSingletonsAndHost(host);
        }
    }
}
