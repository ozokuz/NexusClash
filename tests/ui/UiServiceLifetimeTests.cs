using System;
using System.Linq;
using System.Reflection;
using GdUnit4;
using Godot;
using NexusClash.Tests.Shared;
using NexusClash.Ui.Dialogs.Controls;
using NexusClash.Ui.Dialogs.Settings;
using NexusClash.Ui.Kit;
using NexusClash.Ui.Screens;
using FieldGuideDialog = NexusClash.Ui.Dialogs.FieldGuide.FieldGuide;
using static GdUnit4.Assertions;

namespace NexusClash.Tests.Ui;

/// <summary>
/// UI services follow the service lifetimes in CODING_STANDARDS.md: the tooltip service is an
/// app-lifetime autoload, while the dialogs and the match flow live in the scene that opened
/// them and are found through the tree, never through a static Instance.
/// </summary>
[TestSuite]
public sealed class UiServiceLifetimeTests
{
    [TestCase]
    [RequireGodotRuntime]
    public void TooltipServiceIsTheProjectAutoload()
    {
        SceneTree tree = (SceneTree)Engine.GetMainLoop();
        AssertThat(ProjectSettings.GetSetting("autoload/" + TooltipService.AutoloadName).AsString())
            .IsEqual("*" + TooltipService.AutoloadPath);

        Node3D host = new() { Name = "TooltipLookupHost" };
        tree.Root.AddChild(host);
        try
        {
            TooltipService? service = TooltipService.From(host);
            AssertThat(service).IsNotNull();
            AssertThat(service!.GetParent()).IsEqual(tree.Root);
            AssertThat(service.Name.ToString()).IsEqual(TooltipService.AutoloadName);
            AssertThat(tree.Root.GetChildren().OfType<TooltipService>().Count()).IsEqual(1);
        }
        finally
        {
            UiTestHelper.CleanupUiSingletonsAndHost(host);
        }

        AssertThat(GodotObject.IsInstanceValid(TooltipService.From(tree.Root))).IsTrue();
    }

    [TestCase]
    public void NoUiTypeKeepsAStaticInstance()
    {
        Type[] offenders = typeof(TooltipService).Assembly.GetTypes()
            .Where(type => type.Namespace != null && type.Namespace.StartsWith("NexusClash.Ui", StringComparison.Ordinal))
            .Where(type => type.GetMember("Instance", MemberTypes.Property | MemberTypes.Field,
                BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic).Length > 0
                || type.GetField("instance", BindingFlags.Static | BindingFlags.NonPublic) != null)
            .ToArray();
        AssertThat(offenders.Select(type => type.FullName).ToArray()).IsEmpty();
    }

    [TestCase]
    [RequireGodotRuntime]
    public void DialogsAreFoundInTheSceneThatOpenedThemAndLeaveWithIt()
    {
        SceneTree tree = (SceneTree)Engine.GetMainLoop();
        Node3D host = new() { Name = "DialogScopeHost" };
        tree.Root.AddChild(host);
        try
        {
            SettingsPanel settings = SettingsPanel.Ensure(host);
            ControlsOverlay controls = ControlsOverlay.Ensure(host);
            FieldGuideDialog guide = FieldGuideDialog.Ensure(host);

            AssertThat(settings.GetParent()).IsEqual(host);
            AssertThat(SettingsPanel.Ensure(host)).IsEqual(settings);
            AssertThat(ControlsOverlay.Find(host)).IsEqual(controls);
            AssertThat(FieldGuideDialog.Find(host)).IsEqual(guide);

            AssertThat(SettingsPanel.IsOpenIn(host)).IsFalse();
            settings.Open();
            AssertThat(SettingsPanel.IsOpenIn(host)).IsTrue();
            guide.Open();
            AssertThat(guide.IsOpen).IsTrue();
            AssertThat(FieldGuideDialog.IsOpenIn(host)).IsTrue();
        }
        finally
        {
            UiTestHelper.CleanupUiSingletonsAndHost(host);
        }

        AssertThat(SettingsPanel.Find(tree.Root)).IsNull();
        AssertThat(ControlsOverlay.Find(tree.Root)).IsNull();
        AssertThat(FieldGuideDialog.Find(tree.Root)).IsNull();
        AssertThat(MatchFlowController.Find(tree.Root)).IsNull();
    }
}
