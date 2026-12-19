using System;
using Godot;

namespace NexusClash.Ui.Kit;

/// <summary>
/// A UiKit button authored in ui_button.tscn: label, optional hotkey badge and optional icon.
/// Its look comes from a Button theme variation (see <see cref="UiStyles"/>); the script only
/// handles text, the pressed nudge and click forwarding.
/// </summary>
public sealed partial class UiButton : Button
{
    public const float PressOffset = 1f;
    public const float BadgeReserve = 30f;

    [Export] private Control content = null!;
    [Export] private Label label = null!;
    [Export] private UiHotkeyBadge badge = null!;
    [Export] private TextureRect iconRect = null!;

    private bool pressedVisual;

    public Label Label => label;
    public UiHotkeyBadge? Badge => badge.Visible ? badge : null;
    public TextureRect? IconRect => iconRect.Visible ? iconRect : null;
    public Control Content => content;
    public Color BaseColor => StyleColor("normal");
    public Color HoverColor => StyleColor("hover");
    public Color PressedColor => StyleColor("pressed");
    public Color BorderColor => GetThemeStylebox("normal") is StyleBoxFlat box ? box.BorderColor : Colors.Transparent;
    public int CornerRadius => GetThemeStylebox("normal") is StyleBoxFlat box ? box.CornerRadiusTopLeft : 0;
    public bool IsPressedVisual => pressedVisual;

    public new string Text
    {
        get => label.Text;
        set
        {
            string text = value ?? string.Empty;
            if (label.Text != text)
            {
                label.Text = text;
            }
        }
    }

    public bool Interactable
    {
        get => !Disabled;
        set => Disabled = !value;
    }

    /// <summary>Applies the per-instance options: variation, height, label style, hotkey and padding.</summary>
    public void Configure(string text, UiButtonOptions options, Action? onClick)
    {
        ThemeTypeVariation = options.Variation;
        CustomMinimumSize = new Vector2(0f, options.Height);

        label.ThemeTypeVariation = options.TextStyle.Variation;
        label.HorizontalAlignment = options.TextStyle.Alignment;
        label.Text = text ?? string.Empty;

        float rightPad = options.Padding;
        bool hasHotkey = !string.IsNullOrEmpty(options.Hotkey);
        badge.Visible = hasHotkey;
        if (hasHotkey)
        {
            badge.Key = options.Hotkey!;
            badge.OffsetRight = -options.Padding;
            rightPad += BadgeReserve;
        }

        float leftPad = hasHotkey ? Mathf.Max(options.Padding, rightPad) : options.Padding;
        label.OffsetLeft = leftPad;
        label.OffsetRight = -rightPad;

        if (onClick != null)
        {
            Pressed += onClick;
        }
    }

    /// <summary>Shows a centred icon instead of the label.</summary>
    public void ShowIcon(Texture2D? texture, float size, Color tint)
    {
        label.Visible = false;
        iconRect.Visible = true;
        iconRect.Texture = texture;
        iconRect.Modulate = tint;
        iconRect.CustomMinimumSize = new Vector2(size, size);
        iconRect.OffsetLeft = -size * 0.5f;
        iconRect.OffsetRight = size * 0.5f;
        iconRect.OffsetTop = -size * 0.5f;
        iconRect.OffsetBottom = size * 0.5f;
    }

    public void InvokeClick()
    {
        if (Disabled)
        {
            return;
        }

        EmitSignal(BaseButton.SignalName.Pressed);
    }

    public void SetPressedVisual(bool pressed)
    {
        pressedVisual = pressed;
        content.OffsetTop = pressed ? PressOffset : 0f;
        content.OffsetBottom = pressed ? PressOffset : 0f;
    }

    public void SimulatePointerDown()
    {
        if (!Disabled)
        {
            SetPressedVisual(true);
        }
    }

    public void SimulatePointerUp()
    {
        SetPressedVisual(false);
    }

    public void OnButtonDown() => SetPressedVisual(true);

    public void OnButtonUp() => SetPressedVisual(false);

    public void OnMouseExited() => SetPressedVisual(false);

    private Color StyleColor(string styleName) =>
        GetThemeStylebox(styleName) is StyleBoxFlat box ? box.BgColor : Colors.Transparent;
}
