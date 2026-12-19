using System.IO;
using System.Threading.Tasks;
using GdUnit4;
using Godot;
using NexusClash.Systems.Goods;
using NexusClash.Tests.Shared;
using NexusClash.Ui.Dialogs.Settings;
using NexusClash.Ui.Hud.TopStrip;
using NexusClash.Ui.Kit;
using NexusClash.Ui.World;
using static GdUnit4.Assertions;

namespace NexusClash.Tests.Ui.Kit;

/// <summary>
/// GdUnit4 port of Unity's UiKitVerifier: tooltip placement, delay and hiding rules,
/// Exo 2 fonts and weights, rounded panels and buttons, self-sizing panels, and icons.
/// </summary>
[TestSuite]
public sealed class UiKitTests
{
    [TestCase]
    [RequireGodotRuntime]
    public void TooltipPlacementFlipsAtEdgesAndStaysOnScreen()
    {
        Vector2 area = new(1280f, 720f);
        Vector2 size = new(200f, 80f);

        // Room everywhere: right of and above the cursor (Godot Y grows down)
        Vector2 topLeft = TooltipService.ComputeTopLeft(new Vector2(400f, 300f), size, area);
        AssertThat(topLeft.DistanceTo(new Vector2(416f, 300f - 14f - 80f))).IsLess(0.1f);

        // Near right edge: flips left of cursor
        topLeft = TooltipService.ComputeTopLeft(new Vector2(1200f, 300f), size, area);
        AssertThat(topLeft.DistanceTo(new Vector2(1200f - 16f - 200f, 300f - 14f - 80f))).IsLess(0.1f);

        // Near top edge (small Y): flips below cursor
        topLeft = TooltipService.ComputeTopLeft(new Vector2(400f, 30f), size, area);
        AssertThat(topLeft.DistanceTo(new Vector2(416f, 30f + 20f))).IsLess(0.1f);

        // Top-right corner: flips left and below
        topLeft = TooltipService.ComputeTopLeft(new Vector2(1270f, 5f), size, area);
        AssertThat(topLeft.DistanceTo(new Vector2(1270f - 16f - 200f, 5f + 20f))).IsLess(0.1f);

        // Large tooltip stays clamped inside 8px screen margin
        Vector2 big = new(300f, 400f);
        topLeft = TooltipService.ComputeTopLeft(new Vector2(150f, 300f), big, area);
        AssertThat(topLeft.X).IsGreaterEqual(8f);
        AssertThat(topLeft.X + big.X).IsLessEqual(area.X - 8f);
        AssertThat(topLeft.Y).IsGreaterEqual(8f);
        AssertThat(topLeft.Y + big.Y).IsLessEqual(area.Y - 8f);
    }

    [TestCase]
    [RequireGodotRuntime]
    public void Exo2FontsWeightsAndLicenseAreAvailable()
    {
        Theme theme = UiTheme.Resource;
        AssertThat(FontPath(theme.DefaultFont)).IsEqual("Exo2-Regular.ttf");
        AssertThat(FontPath(theme.GetFont("font", UiTextStyle.ButtonSmall.Variation))).IsEqual("Exo2-SemiBold.ttf");
        AssertThat(FontPath(theme.GetFont("font", UiTextStyle.Title.Variation))).IsEqual("Exo2-Bold.ttf");
        AssertThat(FontPath(theme.GetFont("font", UiTextStyle.Heading2.Variation))).IsEqual("Exo2-ExtraBold.ttf");

        string oflPath = GameProjectFiles.GlobalizePath("res://game/ui/kit/fonts/OFL.txt");
        AssertThat(File.Exists(oflPath)).IsTrue();
    }

    [TestCase]
    [RequireGodotRuntime]
    public void PanelAndButtonStylingUsesRoundedStyleBoxAndHoverPressColors()
    {
        SceneTree tree = (SceneTree)Engine.GetMainLoop();
        CanvasLayer canvas = UiKit.Canvas(tree.Root, "VerifyUiKitCanvas", 0);
        try
        {
            UiPanel panel = UiKit.Panel(canvas, "Panel");
            AssertThat(panel.CornerRadius).IsGreaterEqual(5);
            AssertThat(panel.HasShadow).IsFalse();
            AssertThat(panel.Style!.ShadowSize).IsEqual(0);
            AssertThat(panel.BackgroundColor.A).IsLess(1f);
            AssertThat(panel.BorderColor.A).IsGreater(0f);

            UiButton button = UiKit.Button(canvas, "Button", "Resume", new UiButtonOptions { Hotkey = "Esc" });
            AssertThat(button.CornerRadius).IsGreaterEqual(5);
            AssertThat(button.BorderColor.A).IsGreater(0f);
            AssertThat(Brightness(button.HoverColor)).IsGreater(Brightness(button.BaseColor));
            AssertThat(Brightness(button.PressedColor)).IsLess(Brightness(button.BaseColor));
            AssertThat(button.Text).IsEqual("Resume");
            AssertThat(button.Badge).IsNotNull();
            AssertThat(button.Badge!.Key).IsEqual("Esc");

            button.SimulatePointerDown();
            AssertThat(button.IsPressedVisual).IsTrue();
            button.SimulatePointerUp();
            AssertThat(button.IsPressedVisual).IsFalse();

            UiHotkeyBadge badge = UiKit.HotkeyBadge(canvas, "Shift");
            Vector2 badgeMin = badge.GetCombinedMinimumSize();
            AssertThat(badgeMin.X).IsGreater(badgeMin.Y);
        }
        finally
        {
            canvas.GetParent()?.RemoveChild(canvas);
            canvas.Free();
        }
    }

    [TestCase]
    [RequireGodotRuntime]
    public void TooltipDelayContentAndBlockersWork()
    {
        SceneTree tree = (SceneTree)Engine.GetMainLoop();
        CanvasLayer canvas = UiKit.Canvas(tree.Root, "VerifyTooltipCanvas", 0);
        try
        {
            ColorRect target = new() { Name = "AnyElement", CustomMinimumSize = new Vector2(40f, 40f) };
            canvas.AddChild(target);
            UiTooltipTrigger trigger = UiKit.AddTooltip(target, new TooltipContent
            {
                Title = "Wood Station",
                Hotkey = "1",
                Body = "Workers deliver Wood from nearby Deposits into the Stockpile.",
                Cost = new GoodAmounts(20, 10),
                Available = new GoodAmounts(5, 10),
                Warning = "Need 15 more Wood"
            });

            TooltipService service = TooltipService.From(target)!;
            Vector2 pointer = new(100f, 100f);
            AssertThat(service.IsVisible).IsFalse();

            trigger.OnPointerEnter();
            service.Tick(0.2f, pointer);
            AssertThat(service.IsVisible).IsFalse();

            service.Tick(0.2f, pointer);
            AssertThat(service.IsVisible).IsTrue();
            AssertThat(service.TitleLabel!.Text).IsEqual("Wood Station");
            AssertThat(service.WarningLabel!.Text).IsEqual("Need 15 more Wood");
            AssertThat(service.ViewPanel!.TopStrip).IsNotNull();

            service.SetBlocked(TooltipService.BlockPlacing, true);
            service.Tick(1f, pointer);
            AssertThat(service.IsVisible).IsFalse();
            service.SetBlocked(TooltipService.BlockPlacing, false);
            service.Tick(0.2f, pointer);
            AssertThat(service.IsVisible).IsFalse();
            service.Tick(0.2f, pointer);
            AssertThat(service.IsVisible).IsTrue();

            service.SetBlocked(TooltipService.BlockDragSelect, true);
            AssertThat(service.IsVisible).IsFalse();
            service.SetBlocked(TooltipService.BlockDragSelect, false);
            service.Tick(0.4f, pointer);
            AssertThat(service.IsVisible).IsTrue();

            trigger.OnPointerExit();
            service.Tick(0.01f, pointer);
            AssertThat(service.IsVisible).IsFalse();
        }
        finally
        {
            TooltipService.FromMainLoop()?.ResetState();

            canvas.GetParent()?.RemoveChild(canvas);
            canvas.Free();
        }
    }

    [TestCase]
    [RequireGodotRuntime]
    public async Task AutoSizedPanelsTooltipsCursorMessageAndFullscreenToggleHaveExpectedSizes()
    {
        ISceneRunner runner = ISceneRunner.Load(new Node { Name = "UiSizesTestScene" });
        CanvasLayer canvas = UiKit.Canvas(runner.Scene(), "UiSizesCanvas", 10);
        try
        {
            // 1. CursorMessageBox ("Blocked by Deposit") must be a wide single-line pill, not 1-char vertical.
            CursorMessageBox cursor = CursorMessageBox.Create(canvas);
            cursor.Show("Blocked by Deposit", new Vector2(500f, 400f));
            await runner.SimulateFrames(2);
            AssertThat(cursor.Panel.Size.X).IsGreater(100f);
            AssertThat(cursor.Panel.Size.X).IsLessEqual(CursorMessageBox.MaxWidth);
            AssertThat(cursor.Panel.Size.Y).IsLess(50f);

            // 2. NoticeLine must size horizontally rather than collapsing to 1-char width.
            NoticeLine notice = NoticeLine.Create(canvas);
            notice.Show("Deliver Wood cargo first");
            await runner.SimulateFrames(2);
            AssertThat(notice.Panel.Size.X).IsGreater(120f);
            AssertThat(notice.Panel.Size.Y).IsLess(55f);

            // 3. TooltipService ("Robot cap" + multi-word body) must expand up to MaxWidth (300px), not ~90px.
            Control target = new() { Name = "TipTarget", Size = new Vector2(60f, 30f) };
            canvas.AddChild(target);
            UiTooltipTrigger trigger = UiKit.AddTooltip(target, new TooltipContent
            {
                Title = "Robot cap",
                Body = "4 of 24 Robots: 4 alive, 0 being built. Robots waiting in a Production queue do not count."
            });
            TooltipService tip = TooltipService.From(target)!;
            tip.BeginHover(trigger);
            tip.Tick(TooltipService.ShowDelaySeconds + 0.05f, new Vector2(640f, 360f));
            await runner.SimulateFrames(2);
            AssertThat(tip.IsVisible).IsTrue();
            AssertThat(tip.ViewPanel!.Size.X).IsGreater(200f);
            AssertThat(tip.ViewPanel!.Size.X).IsLessEqual(TooltipService.MaxWidth);
            AssertThat(tip.ViewPanel!.TopStrip!.ClipChildren).IsEqual(CanvasItem.ClipChildrenMode.Only);
            tip.EndHover(trigger);

            // 4. SettingsPanel Fullscreen toggle stays 46x26 (not stretched to 36px row height) with direct knob child.
            SettingsPanel settings = SettingsPanel.Ensure(runner.Scene());
            settings.Open();
            await runner.SimulateFrames(2);
            AssertThat(settings.FullscreenToggle.Size.X).IsEqualApprox(46f, 1f);
            AssertThat(settings.FullscreenToggle.Size.Y).IsEqualApprox(26f, 1f);
            AssertThat(settings.FullscreenToggle.SizeFlagsVertical).IsEqual(Control.SizeFlags.ShrinkCenter);
            Control knob = settings.FullscreenToggle.GetNodeOrNull<Control>("Knob");
            AssertThat(knob).IsNotNull();
            AssertThat(knob.Size.X).IsEqualApprox(18f, 0.5f);
            AssertThat(knob.Size.Y).IsEqualApprox(18f, 0.5f);
            AssertThat(knob.Position.Y).IsEqualApprox(4f, 0.5f);
            settings.Close();
        }
        finally
        {
            UiTestHelper.CleanupUiSingletonsAndHost(canvas);
        }
    }

    private static float Brightness(Color c) => c.R + c.G + c.B;

    private static string FontPath(Font font) => font.ResourcePath.GetFile();
}
