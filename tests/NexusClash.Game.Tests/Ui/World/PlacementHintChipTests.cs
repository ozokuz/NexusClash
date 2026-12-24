using GdUnit4;
using Godot;
using NexusClash.Data;
using NexusClash.Tests.Shared;
using NexusClash.Ui.Kit;
using NexusClash.Ui.World;
using static GdUnit4.Assertions;
using NexusClash.Tools;

namespace NexusClash.Tests.Ui.World;

/// <summary>
/// Verifies that PlacementHintChip is authored as placement_hint_chip.tscn with theme-driven
/// styling and preserves its ready, waiting-for-goods, and hidden states.
/// </summary>
[TestSuite]
public sealed class PlacementHintChipTests
{
    [TestCase]
    [RequireGodotRuntime]
    public void PlacementHintChipIsTheAuthoredSceneWithNoStylingOverrides()
    {
        var tree = (SceneTree)Engine.GetMainLoop();
        CanvasLayer canvas = UiKit.Canvas(tree.Root, "PlacementHintSceneCanvas", 0);
        try
        {
            var chip = PlacementHintChip.Create(canvas);
            AssertThat(chip.Panel.SceneFilePath).IsEqual(PlacementHintChip.ScenePath);
            AssertThat(chip.IsVisible).IsFalse();
            AssertThat(chip.Panel.AnchorLeft).IsEqualApprox(0.5f, 0.001f);
            AssertThat(chip.Panel.AnchorRight).IsEqualApprox(0.5f, 0.001f);
            AssertThat(chip.Panel.AnchorTop).IsEqualApprox(0f, 0.001f);
            AssertThat(chip.Panel.AnchorBottom).IsEqualApprox(0f, 0.001f);
            AssertThat(chip.Panel.OffsetLeft).IsEqualApprox(0f, 0.01f);
            AssertThat(chip.Panel.OffsetRight).IsEqualApprox(0f, 0.01f);
            AssertThat(chip.Panel.OffsetTop).IsEqualApprox(PlacementHintChip.TopOffset, 0.01f);
            AssertThat(chip.Panel.GrowHorizontal).IsEqual(Control.GrowDirection.Both);
            AssertThat(chip.Panel.MouseFilter).IsEqual(Control.MouseFilterEnum.Ignore);
            AssertThat(ThemeOverrideScanner.FindStylingOverrides(canvas)).IsEmpty();

            chip.Show(BuildingIds.WoodStation, string.Empty);
            AssertThat(chip.IsVisible).IsTrue();
            AssertThat(chip.IsWaiting).IsFalse();
            AssertThat(chip.BuildingName).IsEqual("Wood Station");
            AssertThat(chip.ActionText).IsEqual(PlacementHintChip.ReadyText);
            AssertThat(chip.PlainText).IsEqual("Placing Wood Station · Left-click to place · Shift keep placing · Esc cancel");
            AssertThat(ThemeOverrideScanner.FindStylingOverrides(canvas)).IsEmpty();

            Color readyColor = chip.ActionColor;

            chip.Show(BuildingIds.WoodStation, "12 Ore");
            AssertThat(chip.IsVisible).IsTrue();
            AssertThat(chip.IsWaiting).IsTrue();
            AssertThat(chip.ActionText).IsEqual("waiting for 12 Ore");
            AssertThat(chip.ActionColor).IsNotEqual(readyColor);
            AssertThat(ThemeOverrideScanner.FindStylingOverrides(canvas)).IsEmpty();

            chip.Hide();
            AssertThat(chip.IsVisible).IsFalse();
            AssertThat(chip.IsWaiting).IsFalse();
        }
        finally
        {
            canvas.GetParent()?.RemoveChild(canvas);
            canvas.Free();
        }
    }
}
