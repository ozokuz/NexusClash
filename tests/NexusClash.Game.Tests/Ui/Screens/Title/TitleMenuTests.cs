using System.Collections.Generic;
using System.Linq;
using System;
using GdUnit4;
using Godot;
using NexusClash.App;
using NexusClash.Tests.Shared;
using NexusClash.Ui.Dialogs.Settings;
using NexusClash.Ui.Kit;
using NexusClash.Ui.Screens.Title;
using static GdUnit4.Assertions;

namespace NexusClash.Tests.Ui.Screens.Title;

/// <summary>
/// GdUnit4 port of Unity's TitleMenuVerifier: version display, 8 title actions,
/// Changelog view with release notes, the card hidden under overlays, focus restoration, Create Match routing,
/// and TitleCameraOrbit moving only the camera.
/// </summary>
[TestSuite]
public sealed class TitleMenuTests
{
    [TestCase]
    [RequireGodotRuntime]
    public void TitleScreenShowsVersionActionsChangelogAndOrbitingCamera()
    {
        using IDisposable isolated = UiTestHelper.UseIsolatedSettings("user://test_settings_title_menu.cfg");
        TitleSceneRoot scene = UiTestHelper.CreateTitleScene(out Node3D host);
        try
        {
            TitleScreenController title = scene.TitleController;
            AssertThat(title).IsNotNull();
            AssertThat(TitleScreenController.AppVersion).IsEqual("2.0.0");

            List<Label> cardLabels = UiTestHelper.FindAllOfType<Label>(title.Card);
            AssertThat(cardLabels.Any(l => l.Text.Contains($"v{TitleScreenController.AppVersion}"))).IsTrue();

            UiButton[] actions = title.GetTitleActionButtons();
            string[] expected = { "Create Match", "Join Match", "Replays", "Settings", "Controls", "Field Guide", "Changelog", "Quit" };
            AssertThat(actions.Select(b => b.Text).SequenceEqual(expected)).IsTrue();
            AssertThat(actions.All(b => b.Interactable)).IsTrue();

            // Changelog opens, disables title actions, contains expected notes, closes cleanly
            title.ChangelogButton.InvokeClick();
            AssertThat(title.IsChangelogOpen).IsTrue();
            AssertThat(actions.All(b => !b.Interactable)).IsTrue();
            AssertThat(title.Card.Visible).IsFalse();

            List<RichTextLabel> richNotes = UiTestHelper.FindAllOfType<RichTextLabel>(title.ChangelogCard);
            AssertThat(richNotes.Count).IsGreaterEqual(1);
            AssertThat(richNotes[0].BbcodeEnabled).IsTrue();
            string parsedRichNotes = richNotes[0].GetParsedText();
            AssertThat(parsedRichNotes.Contains("<b>")).IsFalse();
            AssertThat(parsedRichNotes.Contains("</b>")).IsFalse();
            AssertThat(parsedRichNotes.Contains("ENetMultiplayerPeer")).IsTrue();
            AssertThat(parsedRichNotes.Contains("ENetConnection")).IsFalse();

            string notes = string.Join("\n", UiTestHelper.FindAllOfType<Label>(title.ChangelogCard).Select(l => l.Text))
                + "\n" + parsedRichNotes;
            foreach (string phrase in new[]
            {
                $"v{TitleScreenController.AppVersion}", "Assign to Station", "Deliver Cargo", "Construction sites",
                "melee", "8 Crystal", "24 Ammo", "recover", "180°", "Field Guide", "Controls",
                "v1.1.0", "LAN multiplayer", "v1.0.0", "Initial release"
            })
            {
                AssertThat(notes.Contains(phrase, StringComparison.OrdinalIgnoreCase)).IsTrue();
            }

            title.CloseChangelogButton.InvokeClick();
            AssertThat(title.IsChangelogOpen).IsFalse();
            AssertThat(actions.All(b => b.Interactable)).IsTrue();
            AssertThat(title.Card.Visible).IsTrue();
            AssertThat(title.ChangelogButton.HasFocus()).IsTrue();

            // Settings hides the title card the same way and gives focus back on close
            title.SettingsButton.InvokeClick();
            SettingsPanel settings = SettingsPanel.Find(title)!;
            AssertThat(settings.IsOpen).IsTrue();
            AssertThat(title.Card.Visible).IsFalse();
            settings.Close();
            AssertThat(title.Card.Visible).IsTrue();
            AssertThat(title.SettingsButton.HasFocus()).IsTrue();

            // Orbit: only the camera moves, diorama stays fixed
            TitleCameraOrbit? orbit = title.CameraOrbit;
            AssertThat(orbit).IsNotNull();
            AssertThat(scene.Diorama).IsNotNull();

            List<Vector3> worldBefore = new();
            foreach (Node child in scene.Diorama.GetChildren())
            {
                if (child is Node3D n3d)
                {
                    worldBefore.Add(n3d.GlobalPosition);
                }
            }

            Vector3 camBefore = scene.MainCamera.GlobalPosition;
            float yawBefore = orbit!.Yaw;
            float pitchBefore = orbit.Pitch;
            orbit.Advance(10f);
            AssertThat(scene.MainCamera.GlobalPosition.DistanceTo(camBefore)).IsGreater(0.1f);
            AssertThat(Mathf.Abs(Mathf.PosMod(orbit.Yaw - (yawBefore + orbit.DegreesPerSecond * 10f) + 180f, 360f) - 180f)).IsLess(0.05f);
            AssertThat(Mathf.Abs(orbit.Pitch - pitchBefore)).IsLess(0.05f);
            AssertThat(Mathf.Abs(scene.MainCamera.GlobalPosition.DistanceTo(orbit.Focus) - orbit.Distance)).IsLess(0.05f);

            int idx = 0;
            foreach (Node child in scene.Diorama.GetChildren())
            {
                if (child is Node3D n3d)
                {
                    AssertThat(n3d.GlobalPosition).IsEqual(worldBefore[idx++]);
                }
            }

            // Create Match opens Match setup, whose Start routes to NavScene
            string? loadedScene = null;
            SceneRoutes.SetLoaderForTesting(s => loadedScene = s);
            title.CreateMatchButton.InvokeClick();
            AssertThat(title.IsMatchSetupOpen).IsTrue();
            AssertThat(loadedScene).IsNull();
            title.MatchSetup.Preview.WaitForMap();
            title.MatchSetup.StartButton.InvokeClick();
            AssertThat(loadedScene).IsEqual(SceneRoutes.MatchSceneName);
        }
        finally
        {
            UiTestHelper.CleanupUiSingletonsAndHost(host);
        }
    }
}
