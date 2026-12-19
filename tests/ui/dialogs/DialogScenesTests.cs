using System.Linq;
using GdUnit4;
using Godot;
using NexusClash.Tests.Shared;
using NexusClash.Ui.Dialogs.Controls;
using NexusClash.Ui.Dialogs.Settings;
using NexusClash.Ui.Kit;
using FieldGuideDialog = NexusClash.Ui.Dialogs.FieldGuide.FieldGuide;
using static GdUnit4.Assertions;

namespace NexusClash.Tests.Ui.Dialogs;

/// <summary>
/// The settings, controls and Field Guide dialogs are authored scenes: each opens as an instance
/// of its .tscn with its card laid out in the editor, not assembled in code.
/// </summary>
[TestSuite]
public sealed class DialogScenesTests
{
    private const string DialogFolder = "res://game/ui/dialogs/";

    [TestCase]
    [RequireGodotRuntime]
    public void SettingsPanelIsAnAuthoredScene()
    {
        Node3D host = CreateHost();
        try
        {
            SettingsPanel panel = SettingsPanel.Ensure(host);
            AssertThat(panel.SceneFilePath).IsEqual(DialogFolder + "settings/settings_panel.tscn");
            AssertThat(panel.Card.Owner).IsEqual(panel);
            AssertThat(panel.DoneButton.Owner).IsEqual(panel);
            AssertThat(panel.FullscreenToggle.Owner).IsEqual(panel);
            AssertThat(panel.QualityButtons.All(button => button.Owner == panel)).IsTrue();
            AssertThat(panel.QualityButtons.Select(button => button.Text).ToArray())
                .ContainsExactly("Low", "Medium", "High");
        }
        finally
        {
            UiTestHelper.CleanupUiSingletonsAndHost(host);
        }
    }

    [TestCase]
    [RequireGodotRuntime]
    public void ControlsOverlayIsAnAuthoredSceneListingControlBindings()
    {
        Node3D host = CreateHost();
        try
        {
            ControlsOverlay overlay = ControlsOverlay.Ensure(host);
            AssertThat(overlay.SceneFilePath).IsEqual(DialogFolder + "controls/controls_overlay.tscn");
            AssertThat(overlay.Card.Owner).IsEqual(overlay);
            AssertThat(overlay.CloseButton.Owner).IsEqual(overlay);

            Label[] rowDescriptions = UiTestHelper.FindAllOfType<Label>(overlay.Card)
                .Where(label => label.Name == "Description")
                .ToArray();
            AssertThat(rowDescriptions.Length).IsGreater(0);
            AssertThat(rowDescriptions.All(label => label.Owner.SceneFilePath == DialogFolder + "controls/controls_entry_row.tscn"))
                .IsTrue();
        }
        finally
        {
            UiTestHelper.CleanupUiSingletonsAndHost(host);
        }
    }

    [TestCase]
    [RequireGodotRuntime]
    public void FieldGuideIsAnAuthoredScene()
    {
        Node3D host = CreateHost();
        try
        {
            FieldGuideDialog.Ensure(host).Open();
            FieldGuideDialog? guide = FieldGuideDialog.Find(host);
            AssertThat(guide).IsNotNull();
            AssertThat(guide!.SceneFilePath).IsEqual(DialogFolder + "field_guide/field_guide.tscn");
            AssertThat(guide.Card.Owner).IsEqual(guide);
            AssertThat(guide.NextButton.Owner).IsEqual(guide);
            AssertThat(guide.CloseButton.Owner).IsEqual(guide);
            AssertThat(guide.PageIndex).IsEqual(0);
        }
        finally
        {
            UiTestHelper.CleanupUiSingletonsAndHost(host);
        }
    }

    private static Node3D CreateHost()
    {
        SceneTree tree = (SceneTree)Engine.GetMainLoop();
        Node3D host = new() { Name = "DialogSceneHost" };
        tree.Root.AddChild(host);
        return host;
    }
}
