using System.Collections.Generic;
using GdUnit4;
using Godot;
using NexusClash.Data;
using NexusClash.Simulation;
using NexusClash.Simulation.Goods;
using NexusClash.Systems.Goods;
using NexusClash.Tests.Shared;
using NexusClash.Ui.Kit;
using static GdUnit4.Assertions;

namespace NexusClash.Tests.Ui.Kit;

/// <summary>
/// The UI kit is authored content: the project Theme is Game/Ui/Kit/theme.tres, and the kit
/// widgets are scene instances that take their whole look from it.
/// </summary>
[TestSuite]
public sealed class ThemeAndWidgetSceneTests
{
    private const string ThemePath = "res://Game/Ui/Kit/theme.tres";
    private const string Exo2Path = "res://Game/Ui/Kit/Fonts/Exo2-Regular.ttf";

    [TestCase]
    [RequireGodotRuntime]
    public void ProjectDefaultThemeIsTheKitThemeWithExo2()
    {
        AssertThat(GameProjectSettings.Get("gui/theme/custom").AsString()).IsEqual(ThemePath);

        Theme theme = GameProjectSettings.LoadTheme();
        AssertThat(theme.ResourcePath).IsEqual(ThemePath);
        AssertThat(theme.DefaultFontSize).IsEqual(14);
        AssertThat(theme.DefaultFont.ResourcePath).IsEqual(Exo2Path);

        Control control = new();
        try
        {
            AssertThat(control.GetThemeDefaultFont().ResourcePath).IsEqual(Exo2Path);
            AssertThat(control.GetThemeDefaultFontSize()).IsEqual(14);
        }
        finally
        {
            control.Free();
        }
    }

    [TestCase]
    [RequireGodotRuntime]
    public void ThemeStyleBoxesAreStandaloneResourcesGroupedByUsage()
    {
        Theme theme = GameProjectSettings.LoadTheme();
        List<string> embedded = new();
        foreach (string type in theme.GetStyleboxTypeList())
        {
            foreach (string name in theme.GetStyleboxList(type))
            {
                string path = theme.GetStylebox(name, type).ResourcePath;
                bool grouped = path.StartsWith("res://Game/Ui/Kit/Theme/Common/")
                    || path.StartsWith("res://Game/Ui/Kit/Theme/Hud/")
                    || path.StartsWith("res://Game/Ui/Kit/Theme/Screens/");
                if (!grouped || !path.EndsWith(".tres"))
                {
                    embedded.Add($"{type}/{name}: {path}");
                }
            }
        }

        AssertThat(theme.GetStyleboxTypeList()).Contains("PrimaryButton", "HudPanel", "ToggleKnob");
        AssertThat(embedded).IsEmpty();
    }

    [TestCase]
    [RequireGodotRuntime]
    public void KitWidgetsAreAuthoredScenesStyledOnlyByTheTheme()
    {
        var tree = (SceneTree)Engine.GetMainLoop();
        CanvasLayer canvas = UiKit.Canvas(tree.Root, "WidgetSceneCanvas", 0);
        try
        {
            UiPanel panel = UiKit.Panel(canvas, "Panel", new UiPanelOptions { Variation = UiStyles.CardPanel });
            UiKit.AddTopStrip(panel, 5f, UiStyles.CardTopStripMask);
            AssertThat(panel.SceneFilePath).IsEqual("res://Game/Ui/Kit/ui_panel.tscn");
            AssertThat(panel.CornerRadius).IsEqual(16);

            UiButton button = UiKit.Button(panel.Content, "Button", "Resume",
                new UiButtonOptions { Variation = UiStyles.PrimaryButton, Hotkey = "Esc" });
            AssertThat(button.SceneFilePath).IsEqual("res://Game/Ui/Kit/ui_button.tscn");
            AssertThat(button.BaseColor).IsEqual(Color.Color8(35, 145, 170));
            AssertThat(button.Badge!.Visible).IsTrue();
            AssertThat(button.Badge.Key).IsEqual("Esc");
            UiKit.IconButton(panel.Content, "IconButton", UiIcon.Pause);

            UiBarRow bar = UiKit.BarRow(panel.Content, "Bar");
            AssertThat(bar.SceneFilePath).IsEqual("res://Game/Ui/Kit/ui_bar_row.tscn");
            bar.Set(0.5f, "5/10", UiStyles.BarFillGood, GoodCatalog.GetBarColor(ShippedGoods.Wood));
            AssertThat(bar.FillColor).IsEqual(Color.Color8(192, 138, 85));

            UiCostRow cost = UiKit.CostRow(panel.Content, "Cost");
            AssertThat(cost.SceneFilePath).IsEqual("res://Game/Ui/Kit/ui_cost_row.tscn");
            cost.SetCost(ShippedGoods.Of(20, 10), ShippedGoods.Of(5, 10));
            AssertThat(cost.AmountColor(ShippedGoods.Wood)).IsEqual(Color.Color8(239, 90, 90));
            AssertThat(cost.AmountColor(ShippedGoods.Ore)).IsEqual(Color.Color8(240, 247, 250));

            UiHotkeyBadge badge = UiKit.HotkeyBadge(panel.Content, "Shift");
            AssertThat(badge.SceneFilePath).IsEqual("res://Game/Ui/Kit/ui_hotkey_badge.tscn");
            UiKit.Label(panel.Content, "Heading", "Settings", UiTextStyle.Heading2Accent);
            UiKit.InputField(panel.Content, "Input", "192.168.1.10:7777");
            UiKit.Backdrop(canvas, "Backdrop");

            List<string> overrides = ThemeOverrideScanner.FindStylingOverrides(canvas);
            AssertThat(overrides).IsEmpty();
        }
        finally
        {
            canvas.GetParent()?.RemoveChild(canvas);
            canvas.Free();
        }
    }

    [TestCase]
    [RequireGodotRuntime]
    public void TooltipIsTheAuthoredTooltipScene()
    {
        var tree = (SceneTree)Engine.GetMainLoop();
        CanvasLayer canvas = UiKit.Canvas(tree.Root, "TooltipSceneCanvas", 0);
        try
        {
            Control target = new() { Name = "Target", CustomMinimumSize = new Vector2(40f, 40f) };
            canvas.AddChild(target);
            UiTooltipTrigger trigger = UiKit.AddTooltip(target, new TooltipContent
            {
                Title = "Wood Station",
                Hotkey = "1",
                Body = "Workers deliver Wood from nearby Deposits into the Stockpile.",
                Cost = ShippedGoods.Of(20, 10),
                Available = ShippedGoods.Of(5, 10),
                Warning = "Need 15 more Wood"
            });

            TooltipService service = TooltipService.From(target)!;
            trigger.OnPointerEnter();
            service.Tick(TooltipService.ShowDelaySeconds + 0.05f, new Vector2(300f, 300f));
            AssertThat(service.IsVisible).IsTrue();
            AssertThat(service.ViewPanel!.Owner.SceneFilePath).IsEqual("res://Game/Ui/Kit/tooltip.tscn");
            AssertThat(service.WarningLabel!.GetThemeColor("font_color")).IsEqual(Color.Color8(239, 90, 90));
            AssertThat(ThemeOverrideScanner.FindStylingOverrides(service)).IsEmpty();
        }
        finally
        {
            UiTestHelper.CleanupUiSingletonsAndHost(canvas);
        }
    }
}
