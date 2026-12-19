using System.Collections.Generic;
using GdUnit4;
using Godot;
using NexusClash.App;
using NexusClash.Match;
using NexusClash.Systems.Lan;
using NexusClash.Tests.Shared;
using NexusClash.Ui.Hud.Playback;
using NexusClash.Ui.Kit;
using static GdUnit4.Assertions;

namespace NexusClash.Tests.Ui.Hud.Playback;

/// <summary>
/// The playback bar in the HUD: with Bots in every Seat it pauses the match and picks a speed from
/// 0.5× to 8×; whenever a human holds a Seat it is hidden.
/// </summary>
[TestSuite]
[RequireGodotRuntime]
public sealed class PlaybackBarTests
{
    private Node3D? _host;
    private bool _lan;

    [AfterTest]
    public void TearDown()
    {
        if (_lan)
        {
            LanTestHelper.CleanupLanAndUi(_host);
        }
        else if (_host != null)
        {
            UiTestHelper.CleanupUiSingletonsAndHost(_host);
        }

        _host = null;
        _lan = false;
    }

    private NavSceneRoot LoadMatch(MatchSeats seats)
    {
        SceneRoutes.UseMatchSettings(MatchSettings.Default with { Seats = seats });
        NavSceneRoot nav = UiTestHelper.CreateMatchScene(out Node3D created);
        _host = created;
        return nav;
    }

    private static List<string> Labels(IReadOnlyList<UiButton> buttons)
    {
        List<string> labels = new();
        foreach (UiButton button in buttons)
        {
            labels.Add(button.Text);
        }

        return labels;
    }

    [TestCase]
    public void InABotMatchTheBarOffersPauseAndEverySpeedWithNormalChosen()
    {
        PlaybackBarView bar = LoadMatch(MatchSeats.BotVsBot).Hud!.PlaybackBar;

        AssertThat(bar.IsShown).IsTrue();
        AssertThat(Labels(bar.SpeedButtons)).ContainsExactly("0.5×", "1×", "2×", "4×", "8×");
        AssertThat(bar.SelectedSpeed).IsEqual(1f);
        AssertThat(bar.PauseButton.IconRect!.Texture).IsEqual(UiIcons.Get(UiIcon.Pause));
    }

    [TestCase]
    public void ClickingASpeedRunsTheMatchAtThatSpeed()
    {
        NavSceneRoot nav = LoadMatch(MatchSeats.BotVsBot);
        PlaybackBarView bar = nav.Hud!.PlaybackBar;

        bar.SpeedButtons[4].InvokeClick();

        AssertThat(nav.MatchController.PlaybackSpeed).IsEqual(8f);
        AssertThat(bar.SelectedSpeed).IsEqual(8f);
        AssertThat(bar.SpeedButtons[4].ThemeTypeVariation.ToString()).IsEqual(UiStyles.SegmentSelectedButton);
        AssertThat(bar.SpeedButtons[1].ThemeTypeVariation.ToString()).IsEqual(UiStyles.SegmentButton);
    }

    [TestCase]
    public void ThePauseButtonPausesAndResumesWithoutOpeningThePauseMenu()
    {
        NavSceneRoot nav = LoadMatch(MatchSeats.BotVsBot);
        PlaybackBarView bar = nav.Hud!.PlaybackBar;

        bar.PauseButton.InvokeClick();
        AssertThat(nav.MatchController.IsPlaybackPaused).IsTrue();
        AssertThat(bar.PauseButton.IconRect!.Texture).IsEqual(UiIcons.Get(UiIcon.Play));
        AssertThat(nav.MatchFlow!.IsPauseScreenVisible).IsFalse();

        bar.PauseButton.InvokeClick();
        AssertThat(nav.MatchController.IsPlaybackPaused).IsFalse();
        AssertThat(bar.PauseButton.IconRect!.Texture).IsEqual(UiIcons.Get(UiIcon.Pause));
    }

    [TestCase]
    public void TheBarIsHiddenWhenTheHostHoldsASeat()
    {
        PlaybackBarView bar = LoadMatch(MatchSeats.HostVsBot).Hud!.PlaybackBar;

        AssertThat(bar.IsShown).IsFalse();
    }

    [TestCase]
    public void TheBarIsHiddenWhenAGuestHoldsASeat()
    {
        SceneRoutes.UseMatchSettings(MatchSettings.Default with { Seats = MatchSeats.HostVsGuest });
        _lan = true;
        NavSceneRoot nav = LanTestHelper.CreateLanMatchScene(NetworkRole.LanHost, out Node3D created);
        _host = created;

        AssertThat(nav.Hud!.PlaybackBar.IsShown).IsFalse();
        AssertThat(nav.MatchController.CanChangePlaybackSpeed).IsFalse();
    }
}
