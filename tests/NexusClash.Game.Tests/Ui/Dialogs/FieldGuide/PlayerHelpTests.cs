using System.Collections.Generic;
using System.Linq;
using System;
using GdUnit4;
using Godot;
using NexusClash.Tests.Shared;
using NexusClash.Ui.Dialogs.Controls;
using NexusClash.Ui.Screens.Title;
using FieldGuideDialog = NexusClash.Ui.Dialogs.FieldGuide.FieldGuide;
using static GdUnit4.Assertions;

namespace NexusClash.Tests.Ui.Dialogs.FieldGuide;

/// <summary>
/// GdUnit4 port of Unity's PlayerHelpVerifier: Field Guide 7 pages with illustrations
/// and glossary-consistent Worker instructions, plus Controls overlay bindings.
/// </summary>
[TestSuite]
public sealed class PlayerHelpTests
{
    [TestCase]
    [RequireGodotRuntime]
    public void FieldGuideHasAllSevenIllustratedPagesAndControlsListsWorkerOrders()
    {
        TitleSceneRoot scene = UiTestHelper.CreateTitleScene(out Node3D host);
        try
        {
            TitleScreenController title = scene.TitleController;

            // Open Field Guide from title
            title.FieldGuideButton.InvokeClick();
            AssertThat(FieldGuideDialog.IsOpenIn(host)).IsTrue();

            FieldGuideDialog guide = FieldGuideDialog.Find(host)!;
            AssertThat(guide).IsNotNull();
            AssertThat(guide.PageCount).IsEqual(7);

            HashSet<string> seenPages = new();
            string allCopy = string.Empty;
            while (true)
            {
                string pageTitle = guide.PageTitleLabel.Text;
                string body = guide.PageBodyLabel.Text;
                AssertThat(seenPages.Add(pageTitle)).IsTrue();
                AssertThat(string.IsNullOrWhiteSpace(body)).IsFalse();
                AssertThat(guide.ScreenshotRect.Texture).IsNotNull();
                allCopy += pageTitle + "\n" + body + "\n";

                if (!guide.NextButton.Interactable)
                {
                    break;
                }

                guide.NextButton.InvokeClick();
            }

            AssertThat(seenPages.Count).IsEqual(7);

            foreach (string instruction in new[]
            {
                "Objective:", "destroy the enemy HQ", "losing your own HQ",
                "four Workers", "40 Wood", "20 Ore", "8 Crystal", "0 Metal", "24 Ammo",
                "Wood Station (B 1), then an Ore Station (B 2)", "Command group", "Left-click a valid preview",
                "right-click a friendly Construction site", "Waiting for Worker",
                "Assign to Station", "right-click a finished friendly Resource Station",
                "Alt-right-click", "Deliver Cargo", "Hold Shift while you right-click to queue", "matching cargo", "go idle",
                "melee", "right-click a visible enemy", "only attack when ordered",
                "Ctrl-right-click the ground or the Minimap to Attack-move", "Workers just move",
                "Nothing can be queued after Assign to Station", "unless Auto-rearm is on",
                "idle Robots", "Shift+I", "8 m", "5 HP per second", "2.5%", "five seconds"
            })
            {
                AssertThat(allCopy.Contains(instruction, StringComparison.OrdinalIgnoreCase)).IsTrue();
            }

            AssertThat(allCopy.Contains("Gatherer", StringComparison.OrdinalIgnoreCase)).IsFalse();

            guide.CloseButton.InvokeClick();
            AssertThat(FieldGuideDialog.IsOpenIn(host)).IsFalse();

            // Controls overlay from title
            title.ControlsButton.InvokeClick();
            ControlsOverlay overlay = ControlsOverlay.Find(host)!;
            AssertThat(overlay.IsOpen).IsTrue();

            string overlayText = string.Join("\n", UiTestHelper.FindAllOfType<Label>(overlay.Card).Select(l => l.Text));
            foreach (string desc in new[]
            {
                "Move to a point on the ground",
                "Attack-move (ground or Minimap)",
                "Assign to Station",
                "Build / resume a Construction site",
                "Attack a visible enemy (Workers use melee)",
                "Deliver Cargo (once)",
                "Queue an order after the current one",
                "Queue an Attack-move after the current order",
                "Save selection as group",
                "Select all Idle Robots",
                "Place building",
                "Queue Worker"
            })
            {
                AssertThat(overlayText.Contains(desc)).IsTrue();
            }

            overlay.CloseButton.InvokeClick();
            AssertThat(overlay.IsOpen).IsFalse();
        }
        finally
        {
            UiTestHelper.CleanupUiSingletonsAndHost(host);
        }
    }
}
