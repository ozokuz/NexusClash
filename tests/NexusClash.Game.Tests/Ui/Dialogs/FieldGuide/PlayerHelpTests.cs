using System.Collections.Generic;
using System.Linq;
using System;
using System.Threading.Tasks;
using GdUnit4;
using Godot;
using NexusClash.Match;
using NexusClash.Tests.Shared;
using NexusClash.Ui.Dialogs.Controls;
using NexusClash.Ui.Screens.Title;
using FieldGuideDialog = NexusClash.Ui.Dialogs.FieldGuide.FieldGuide;
using static GdUnit4.Assertions;

namespace NexusClash.Tests.Ui.Dialogs.FieldGuide;

/// <summary>
/// GdUnit4 port of Unity's PlayerHelpVerifier: Field Guide pages with illustrations
/// and glossary-consistent Worker instructions, plus Controls overlay bindings.
/// </summary>
[TestSuite]
public sealed class PlayerHelpTests
{
    [TestCase]
    [RequireGodotRuntime]
    public void EveryFieldGuidePageIsIllustratedAndControlsListsWorkerOrders()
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

            AssertThat(seenPages.Count).IsEqual(guide.PageCount);

            MatchRulesResource rules = MatchConfig.LoadDefaultRules();
            foreach (string instruction in new[]
            {
                "Objective:", "destroy the enemy HQ", "losing your own HQ",
                "0 Metal", "without a crew",
                "Scrap", "Crank", "Stabbers", "Boomers", "Boss Grizzik", "Auntie Fizz", "Warmother Ursha", "Weakness:", "Munitions Factory", "Mana Well", "House", "Retrain", "Guards", "Mages", "Smelter", "Arcane Towers",
                "Wood Station (B 1), then an Ore Station (B 2)", "Command group", "Left-click a valid preview",
                "right-click a friendly Construction site", "Waiting for Worker",
                "Assign to Station", "right-click a finished friendly Resource Station",
                "Alt-right-click", "Deliver Cargo", "Hold Shift while you right-click to queue", "matching cargo", "go idle",
                "melee", "right-click a visible enemy", "only attack when ordered",
                "Ctrl-right-click the ground or the Minimap to Attack-move", "Workers just move",
                "Nothing can be queued after Assign to Station", "unless Auto-rearm is on",
                "idle Units", "Shift+I", "Press H to select your Hero", "Revive Now", $"{rules.HeroHomeHealPerSecond:0} HP per second", $"after {rules.HeroRespawnSeconds:0} seconds", $"within {rules.UnitHqHealRange:0} m of their own HQ", $"{rules.UnitHqHealPerSecond:0} HP per second after {rules.RecoveryDelaySeconds:0} seconds", "regain HP"
            })
            {
                AssertThat(allCopy.Contains(instruction, StringComparison.OrdinalIgnoreCase)).IsTrue();
            }

            AssertThat(allCopy.Contains("Gatherer", StringComparison.OrdinalIgnoreCase)).IsFalse();
            AssertThat(allCopy.Contains('{')).IsFalse(); // Every number it names was found.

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
                "Select all Idle Units",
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

    [TestCase]
    [RequireGodotRuntime]
    public async Task EveryFieldGuidePageFitsTheSmallestScreen()
    {
        TitleSceneRoot scene = UiTestHelper.CreateTitleScene(out Node3D host);
        try
        {
            scene.TitleController.FieldGuideButton.InvokeClick();
            FieldGuideDialog guide = FieldGuideDialog.Find(host)!;
            var tree = (SceneTree)Engine.GetMainLoop();
            for (int page = 0; page < guide.PageCount; page++)
            {
                for (int i = 0; i < 3; i++)
                {
                    await tree.ToSignal(tree, SceneTree.SignalName.ProcessFrame);
                }

                AssertThat(guide.Card.Size.Y).OverrideFailureMessage($"\"{guide.PageTitleLabel.Text}\" is {guide.Card.Size.Y} high.").IsBetween(1f, 720f);
                guide.NextButton.InvokeClick();
            }
        }
        finally
        {
            UiTestHelper.CleanupUiSingletonsAndHost(host);
        }
    }
}
