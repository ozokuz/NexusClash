using System.Linq;
using GdUnit4;
using Godot;
using NexusClash.App;
using NexusClash.Ui.Kit;
using NexusClash.Ui.Screens;
using NexusClash.Ui.Screens.Title;
using static GdUnit4.Assertions;

namespace NexusClash.Tests.Ui.Screens;

/// <summary>
/// The title, pause and result screens are authored scenes: instancing them, before they enter
/// the tree and run any code, already gives the camera orbit, menu layout and overlay screens.
/// </summary>
[TestSuite]
public sealed class ScreenScenesTests
{
    [TestCase]
    [RequireGodotRuntime]
    public void TitleSceneAuthorsCameraOrbitMenuAndJoinMatch()
    {
        TitleSceneRoot scene = GD.Load<PackedScene>(SceneRoutes.TitleScenePath).Instantiate<TitleSceneRoot>();
        try
        {
            AssertThat(scene.MainCamera).IsNotNull();
            AssertThat(scene.CameraOrbit).IsNotNull();
            AssertThat(scene.CameraOrbit.GetParent()).IsEqual(scene.MainCamera);
            AssertThat(scene.Diorama.GetChildCount()).IsEqual(11);

            TitleScreenController title = scene.TitleController;
            string[] expected = { "Create Match", "Join Match", "Replays", "Settings", "Controls", "Field Guide", "Changelog", "Quit" };
            AssertThat(title.GetTitleActionButtons().Select(b => b.Text).SequenceEqual(expected)).IsTrue();
            AssertThat(title.JoinMatch.Visible).IsFalse();
            AssertThat(title.JoinMatch.ConnectButton.Text).IsEqual("Connect");
            AssertThat(title.ChangelogOverlay.Visible).IsFalse();
        }
        finally
        {
            scene.Free();
        }
    }

    [TestCase]
    [RequireGodotRuntime]
    public void MatchFlowSceneAuthorsHiddenPauseConfirmAndResultScreens()
    {
        MatchFlowController flow = GD.Load<PackedScene>(MatchFlowController.ScenePath).Instantiate<MatchFlowController>();
        try
        {
            AssertThat(flow.PauseResumeButton!.Text).IsEqual("Resume");
            AssertThat(flow.PauseQuitButton!.Text).IsEqual("Quit to Title");
            AssertThat(flow.ConfirmCancelButton!.Text).IsEqual("Cancel");
            AssertThat(flow.VictoryRestartButton!.Text).IsEqual("Restart");
            AssertThat(flow.DefeatQuitToTitleButton!.Text).IsEqual("Quit to title");
            AssertThat(flow.InterruptedHeading!.Text).IsEqual("Match Interrupted");

            UiPanel?[] cards = { flow.PauseCard, flow.ConfirmCard, flow.VictoryCard, flow.DefeatCard, flow.InterruptedCard };
            AssertThat(cards.All(card => card != null)).IsTrue();
            AssertThat(flow.IsPauseScreenVisible || flow.IsConfirmVisible || flow.IsVictoryScreenVisible
                || flow.IsDefeatScreenVisible || flow.IsInterruptedScreenVisible).IsFalse();
        }
        finally
        {
            flow.Free();
        }
    }
}
