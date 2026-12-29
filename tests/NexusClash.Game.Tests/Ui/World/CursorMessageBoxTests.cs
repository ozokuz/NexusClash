using GdUnit4;
using Godot;
using NexusClash.Tests.Shared;
using NexusClash.Ui.Kit;
using NexusClash.Ui.World;
using static GdUnit4.Assertions;

namespace NexusClash.Tests.Ui.World;

/// <summary>
/// The cursor message box flashes red on a refused click: it holds the flash colour for the
/// first 40% of half a second, fades linearly back to the resting error colour, then returns
/// to its themed look. The box and its flash are authored content, not code-built styling.
/// </summary>
[TestSuite]
public sealed class CursorMessageBoxTests
{
    private static readonly Color _flashBg = new(0.78431374f, 0.19607843f, 0.19607843f, 0.9490196f);
    private static Color _restingBg => UiLook.Shown.PaintOf("error").FillIn(UiFrameState.Normal, UiLook.Shown);

    [TestCase]
    [RequireGodotRuntime]
    public void RefusedClickFlashHoldsThenFadesToTheRestingColour()
    {
        var tree = (SceneTree)Engine.GetMainLoop();
        CanvasLayer canvas = UiKit.Canvas(tree.Root, "CursorFlashCanvas", 0);
        try
        {
            var box = CursorMessageBox.Create(canvas);
            box.Show("Blocked by Deposit", new Vector2(400f, 300f));
            AssertThat(box.CurrentColor).IsEqual(_restingBg);
            AssertThat(ThemeOverrideScanner.FindStylingOverrides(canvas)).IsEmpty();

            box.Flash("Need 15 more Wood", new Vector2(400f, 300f));
            AssertThat(box.IsFlashing).IsTrue();
            AssertThat(box.CurrentColor).IsEqual(_flashBg);

            box.Tick(0.15f);
            AssertThat(box.CurrentColor).IsEqual(_flashBg);

            box.Tick(0.2f);
            AssertColorApprox(box.CurrentColor, _flashBg.Lerp(_restingBg, 0.5f));

            box.Tick(0.2f);
            AssertThat(box.IsFlashing).IsFalse();
            AssertThat(box.IsVisible).IsTrue();
            AssertThat(box.CurrentColor).IsEqual(_restingBg);
            AssertThat(ThemeOverrideScanner.FindStylingOverrides(canvas)).IsEmpty();

            box.Flash("Need 15 more Wood", new Vector2(400f, 300f));
            box.Tick(0.3f);
            box.Flash("Need 15 more Wood", new Vector2(400f, 300f));
            AssertThat(box.CurrentColor).IsEqual(_flashBg);
            box.HideNow();
            AssertThat(box.IsVisible).IsFalse();
            AssertThat(box.CurrentColor).IsEqual(_restingBg);
            AssertThat(ThemeOverrideScanner.FindStylingOverrides(canvas)).IsEmpty();
        }
        finally
        {
            canvas.GetParent()?.RemoveChild(canvas);
            canvas.Free();
        }
    }

    [TestCase]
    [RequireGodotRuntime]
    public void CursorMessageBoxIsTheAuthoredScene()
    {
        var tree = (SceneTree)Engine.GetMainLoop();
        CanvasLayer canvas = UiKit.Canvas(tree.Root, "CursorSceneCanvas", 0);
        try
        {
            var box = CursorMessageBox.Create(canvas);
            AssertThat(box.Panel.SceneFilePath).IsEqual("res://Game/Ui/World/cursor_message_box.tscn");

            // Each box owns its flash: a second box flashing leaves the first one's fade alone.
            var other = CursorMessageBox.Create(canvas, "OtherCursorMessage");
            box.Flash("Blocked by Deposit", new Vector2(200f, 200f));
            box.Tick(0.35f);
            other.Flash("Need 15 more Wood", new Vector2(400f, 300f));
            AssertColorApprox(box.CurrentColor, _flashBg.Lerp(_restingBg, 0.5f));
            AssertThat(other.CurrentColor).IsEqual(_flashBg);
        }
        finally
        {
            canvas.GetParent()?.RemoveChild(canvas);
            canvas.Free();
        }
    }

    [TestCase]
    [RequireGodotRuntime]
    public void ABriefRefusalHidesAfterItsHoldUnlessShownAgain()
    {
        var tree = (SceneTree)Engine.GetMainLoop();
        CanvasLayer canvas = UiKit.Canvas(tree.Root, "CursorBriefCanvas", 0);
        try
        {
            var box = CursorMessageBox.Create(canvas);
            box.FlashBriefly("Nothing can follow Assign to Station", new Vector2(400f, 300f));
            AssertThat(box.IsFlashing).IsTrue();

            box.Tick(CursorMessageBox.RefusalHoldSeconds - 0.1f);
            AssertThat(box.IsVisible).IsTrue();
            box.Tick(0.2f);
            AssertThat(box.IsVisible).IsFalse();

            // A message shown again (placement's reason, every frame) keeps the box up.
            box.FlashBriefly("Blocked by Deposit", new Vector2(400f, 300f));
            box.Show("Blocked by Deposit", new Vector2(400f, 300f));
            box.Tick(CursorMessageBox.RefusalHoldSeconds + 0.5f);
            AssertThat(box.IsVisible).IsTrue();
        }
        finally
        {
            canvas.GetParent()?.RemoveChild(canvas);
            canvas.Free();
        }
    }

    private static void AssertColorApprox(Color actual, Color expected)
    {
        AssertThat(actual.R).IsEqualApprox(expected.R, 0.002f);
        AssertThat(actual.G).IsEqualApprox(expected.G, 0.002f);
        AssertThat(actual.B).IsEqualApprox(expected.B, 0.002f);
        AssertThat(actual.A).IsEqualApprox(expected.A, 0.002f);
    }
}
