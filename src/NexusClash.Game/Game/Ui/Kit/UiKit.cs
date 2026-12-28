using System;
using Godot;
using NexusClash.App;
using NexusClash.Simulation;
using NexusClash.Simulation.Definitions;

namespace NexusClash.Ui.Kit;

/// <summary>
/// The shared Godot Control UI kit: screens assemble their UI from the authored widget scenes
/// (ui_button.tscn, ui_panel.tscn, ui_bar_row.tscn, ui_cost_row.tscn, ui_hotkey_badge.tscn,
/// ui_top_strip.tscn) through these factories. Every look comes from theme.tres; the factories
/// only pick theme variations and set per-instance layout.
/// </summary>
public static class UiKit
{
    public const string KitFolder = "res://Game/Ui/Kit";
    public const string ButtonScene = KitFolder + "/ui_button.tscn";
    public const string PanelScene = KitFolder + "/ui_panel.tscn";
    public const string RowPanelScene = KitFolder + "/ui_panel_row.tscn";
    public const string FreePanelScene = KitFolder + "/ui_panel_free.tscn";
    public const string TopStripScene = KitFolder + "/ui_top_strip.tscn";
    public const string HotkeyBadgeScene = KitFolder + "/ui_hotkey_badge.tscn";
    public const string CostRowScene = KitFolder + "/ui_cost_row.tscn";
    public const string BarRowScene = KitFolder + "/ui_bar_row.tscn";

    public static readonly Vector2 ReferenceResolution = new(1280f, 720f);

    /// <summary>Loads <paramref name="scenePath"/> via <see cref="ResourceCache"/> and returns a fresh instance.</summary>
    public static T InstantiateScene<T>(string scenePath) where T : Node
    {
        return ResourceCache.Load<PackedScene>(scenePath).Instantiate<T>();
    }

    private static T InstantiateUnder<T>(string scenePath, Node parent, string name) where T : Node
    {
        T node = InstantiateScene<T>(scenePath);
        node.Name = name;
        parent.AddChild(node);
        return node;
    }

    // ------------------------------------------------------------------
    // Per-frame refresh helpers
    // ------------------------------------------------------------------

    public static void SetActive(CanvasItem? item, bool active)
    {
        if (item != null && GodotObject.IsInstanceValid(item) && item.Visible != active)
        {
            item.Visible = active;
        }
    }

    public static void SetText(Label? label, string? value)
    {
        value ??= string.Empty;
        if (label != null && GodotObject.IsInstanceValid(label) && label.Text != value)
        {
            label.Text = value;
        }
    }

    /// <summary>
    /// <see cref="SetText"/> for a text that changes while something stands beside it: its label keeps the widest it ever was, and at least the room for <paramref name="room"/>,
    /// so that a digit more or less moves nothing. <see cref="ForgetWidth"/> begins anew.
    /// </summary>
    public static void SetSteadyText(Label label, string value, string room = "")
    {
        if (label.CustomMinimumSize.X == 0f && room.Length > 0)
        {
            label.Text = room;
            KeepWidth(label);
        }

        SetText(label, value);
        KeepWidth(label);
    }

    public static void ForgetWidth(params Label[] labels)
    {
        foreach (Label label in labels)
        {
            label.CustomMinimumSize = new Vector2(0f, label.CustomMinimumSize.Y);
        }
    }

    private static void KeepWidth(Label label)
    {
        float width = label.GetMinimumSize().X;
        if (width > label.CustomMinimumSize.X)
        {
            label.CustomMinimumSize = new Vector2(width, label.CustomMinimumSize.Y);
        }
    }

    /// <summary>Shows a status line: muted for progress, the error style for a failure.</summary>
    public static void SetStatusText(Label? label, string? value, bool isError)
    {
        SetText(label, value);
        if (label != null && GodotObject.IsInstanceValid(label))
        {
            label.ThemeTypeVariation = (isError ? UiTextStyle.BodyError : UiTextStyle.BodyMuted).Variation;
        }
    }

    // ------------------------------------------------------------------
    // Layout helpers
    // ------------------------------------------------------------------

    public static void FillParent(Control control, float left = 0f, float right = 0f, float top = 0f, float bottom = 0f)
    {
        control.SetAnchorsPreset(Control.LayoutPreset.FullRect);
        control.OffsetLeft = left;
        control.OffsetRight = -right;
        control.OffsetTop = top;
        control.OffsetBottom = -bottom;
    }

    /// <summary>Moves what grows from its anchor to <paramref name="offset"/> from it. Setting its position would fix the size it has now.</summary>
    /// <returns>False when it is there already.</returns>
    public static bool MoveTo(Control control, Vector2 offset)
    {
        if (control.OffsetLeft == offset.X && control.OffsetTop == offset.Y && control.OffsetRight == offset.X && control.OffsetBottom == offset.Y)
        {
            return false;
        }

        (control.OffsetLeft, control.OffsetTop, control.OffsetRight, control.OffsetBottom) = (offset.X, offset.Y, offset.X, offset.Y);
        return true;
    }

    public static Control Spacer(Node parent, float height, string name = "Spacer")
    {
        Control spacer = new()
        {
            Name = name,
            CustomMinimumSize = new Vector2(0f, height),
            MouseFilter = Control.MouseFilterEnum.Ignore
        };
        parent.AddChild(spacer);
        return spacer;
    }

    // ------------------------------------------------------------------
    // Canvas & backdrop
    // ------------------------------------------------------------------

    public static CanvasLayer Canvas(Node? parent, string name, int sortingOrder)
    {
        CanvasLayer layer = new()
        {
            Name = name,
            Layer = sortingOrder,
            ProcessMode = Node.ProcessModeEnum.Always
        };
        if (parent != null)
        {
            parent.AddChild(layer);
        }
        return layer;
    }

    /// <summary>A full-screen shade behind dialogs; blocks clicks to what is under it by default.</summary>
    public static Panel Backdrop(Node parent, string name, string variation = UiStyles.Backdrop, bool blockClicks = true)
    {
        Panel backdrop = new()
        {
            Name = name,
            ThemeTypeVariation = variation,
            MouseFilter = blockClicks ? Control.MouseFilterEnum.Stop : Control.MouseFilterEnum.Ignore
        };
        FillParent(backdrop);
        parent.AddChild(backdrop);
        return backdrop;
    }

    // ------------------------------------------------------------------
    // Text
    // ------------------------------------------------------------------

    public static Label Label(Node parent, string name, string? text, UiTextStyle style)
    {
        Label label = new()
        {
            Name = name,
            Text = text ?? string.Empty,
            MouseFilter = Control.MouseFilterEnum.Ignore
        };
        ApplyStyle(label, style);
        parent.AddChild(label);
        return label;
    }

    /// <summary>Gives a Label its theme variation, alignment and wrapping.</summary>
    public static void ApplyStyle(Label label, UiTextStyle style)
    {
        label.ThemeTypeVariation = style.Variation;
        label.HorizontalAlignment = style.Alignment;
        label.VerticalAlignment = VerticalAlignment.Center;
        label.AutowrapMode = style.Wrap ? TextServer.AutowrapMode.WordSmart : TextServer.AutowrapMode.Off;
    }

    // ------------------------------------------------------------------
    // Panels
    // ------------------------------------------------------------------

    public static UiPanel Panel(Node parent, string name, UiPanelOptions? options = null)
    {
        options ??= new UiPanelOptions();
        string scene = options.Layout switch
        {
            UiPanelLayout.None => FreePanelScene,
            UiPanelLayout.Horizontal => RowPanelScene,
            _ => PanelScene
        };

        UiPanel panel = InstantiateScene<UiPanel>(scene);
        panel.Name = name;
        panel.ThemeTypeVariation = options.Variation;
        panel.MouseFilter = options.RaycastTarget ? Control.MouseFilterEnum.Stop : Control.MouseFilterEnum.Ignore;
        if (options.Width > 0f || options.MinWidth > 0f || options.Height > 0f || options.MinHeight > 0f)
        {
            panel.CustomMinimumSize = new Vector2(
                options.Width > 0f ? options.Width : options.MinWidth,
                options.Height > 0f ? options.Height : options.MinHeight);
        }

        MarginContainer? margin = panel.Margin;
        if (margin != null)
        {
            margin.AddThemeConstantOverride("margin_left", options.Padding.Left);
            margin.AddThemeConstantOverride("margin_right", options.Padding.Right);
            margin.AddThemeConstantOverride("margin_top", options.Padding.Top);
            margin.AddThemeConstantOverride("margin_bottom", options.Padding.Bottom);
            panel.Content.AddThemeConstantOverride("separation", Mathf.RoundToInt(options.Spacing));
        }

        panel.ConfigureSizing(options.Width, options.MaxWidth, options.MinWidth, options.MinHeight);
        parent.AddChild(panel);
        return panel;
    }

    /// <summary>
    /// Adds the two-colour strip along the panel's top edge, clipped to its rounded corners.
    /// <paramref name="maskVariation"/> must match the panel's corner radius.
    /// </summary>
    public static UiTopStrip AddTopStrip(
        UiPanel panel,
        float height,
        string maskVariation = UiStyles.TopStripMask,
        string leftVariation = UiStyles.TopStripPlayer)
    {
        UiTopStrip strip = InstantiateUnder<UiTopStrip>(TopStripScene, panel, "TopStrip");
        strip.Configure(height, maskVariation, leftVariation);
        panel.SetTopStrip(strip, height);
        return strip;
    }

    // ------------------------------------------------------------------
    // Buttons & badges
    // ------------------------------------------------------------------

    public static UiButton Button(Node parent, string name, string text, UiButtonOptions? options = null, Action? onClick = null)
    {
        UiButton button = InstantiateScene<UiButton>(ButtonScene);
        button.Name = name;
        button.Configure(text, options ?? new UiButtonOptions(), onClick);
        parent.AddChild(button);
        return button;
    }

    public static LineEdit InputField(Node parent, string name, string? placeholderText, float height = 42f)
    {
        LineEdit field = new()
        {
            Name = name,
            PlaceholderText = placeholderText ?? string.Empty,
            CustomMinimumSize = new Vector2(240f, height),
            ThemeTypeVariation = UiStyles.LineEdit
        };
        parent.AddChild(field);
        return field;
    }

    /// <summary>A key cap; <paramref name="style"/> picks the label size (Badge or BadgeLarge).</summary>
    public static UiHotkeyBadge HotkeyBadge(Node parent, string key, UiTextStyle? style = null, float minSide = 17f)
    {
        UiHotkeyBadge badge = InstantiateUnder<UiHotkeyBadge>(HotkeyBadgeScene, parent, "HotkeyBadge");
        badge.CustomMinimumSize = new Vector2(minSide, minSide);
        ApplyStyle(badge.Label, style ?? UiTextStyle.Badge);
        badge.Key = key;
        return badge;
    }

    // ------------------------------------------------------------------
    // Icons
    // ------------------------------------------------------------------

    public static TextureRect GoodIcon(Node parent, DefinitionId good, float size)
    {
        return IconRect(parent, $"Icon_{good.Value.ToPascalCase()}", UiIcons.Good(good), size, Colors.White);
    }

    public static TextureRect Icon(Node parent, UiIcon icon, float size, Color? tint = null)
    {
        return IconRect(parent, $"Icon_{icon}", UiIcons.Get(icon), size, tint ?? Colors.White);
    }

    private static TextureRect IconRect(Node parent, string name, Texture2D? texture, float size, Color tint)
    {
        TextureRect rect = new()
        {
            Name = name,
            Texture = texture,
            Modulate = tint,
            CustomMinimumSize = new Vector2(size, size),
            ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize,
            StretchMode = TextureRect.StretchModeEnum.KeepAspectCentered,
            MouseFilter = Control.MouseFilterEnum.Ignore,
            SizeFlagsVertical = Control.SizeFlags.ShrinkCenter
        };
        parent.AddChild(rect);
        return rect;
    }

    public static UiButton IconButton(Node parent, string name, UiIcon icon, UiButtonOptions? options = null, Action? onClick = null, float size = 42f, float iconSize = 18f)
    {
        options ??= new UiButtonOptions { Variation = UiStyles.PanelButton, Height = size };
        UiButton button = Button(parent, name, string.Empty, options, onClick);
        button.CustomMinimumSize = new Vector2(size, size);
        button.ShowIcon(UiIcons.Get(icon), iconSize, UiTheme.TextLight);
        return button;
    }

    // ------------------------------------------------------------------
    // CostRow & BarRow
    // ------------------------------------------------------------------

    /// <summary>A cost row; <paramref name="fontSize"/> is 10, 12 or 14 (theme variations exist for those).</summary>
    public static UiCostRow CostRow(Node parent, string name = "CostRow", float iconSize = 13f, int fontSize = UiCostRow.DefaultFontSize)
    {
        UiCostRow row = InstantiateUnder<UiCostRow>(CostRowScene, parent, name);
        row.Configure(iconSize, fontSize);
        row.SetCost(default);
        return row;
    }

    public static UiBarRow BarRow(Node parent, string name)
    {
        UiBarRow row = InstantiateUnder<UiBarRow>(BarRowScene, parent, name);
        row.Set(0f, string.Empty, UiStyles.BarFillGreen);
        return row;
    }

    // ------------------------------------------------------------------
    // Tooltips
    // ------------------------------------------------------------------

    public static UiTooltipTrigger AddTooltip(Control target, TooltipContent content)
    {
        UiTooltipTrigger trigger = GetOrAddTrigger(target);
        trigger.SetContent(content);
        return trigger;
    }

    public static UiTooltipTrigger AddTooltip(Control target, Func<TooltipContent> provider)
    {
        UiTooltipTrigger trigger = GetOrAddTrigger(target);
        trigger.SetProvider(provider);
        return trigger;
    }

    private static UiTooltipTrigger GetOrAddTrigger(Control target)
    {
        int childCount = target.GetChildCount();
        for (int i = 0; i < childCount; i++)
        {
            if (target.GetChild(i) is UiTooltipTrigger existing && GodotObject.IsInstanceValid(existing))
            {
                return existing;
            }
        }

        UiTooltipTrigger trigger = new() { Name = "TooltipTrigger" };
        target.AddChild(trigger);
        trigger.AttachTo(target);
        return trigger;
    }
}
