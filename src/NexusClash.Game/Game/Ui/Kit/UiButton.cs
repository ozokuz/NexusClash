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

    [Export] private Control _content = null!;
    [Export] private Label _label = null!;
    [Export] private UiHotkeyBadge _badge = null!;
    [Export] private TextureRect _iconRect = null!;

    private bool _pressedVisual;

    public Label Label => _label;
    public UiHotkeyBadge? Badge => _badge.Visible ? _badge : null;
    public TextureRect? IconRect => _iconRect.Visible ? _iconRect : null;
    public Control Content => _content;
    public Color BaseColor => StyleColor("normal");
    public Color HoverColor => StyleColor("hover");
    public Color PressedColor => StyleColor("pressed");
    public Color BorderColor => GetThemeStylebox("normal") is StyleBoxFlat box ? box.BorderColor : Colors.Transparent;
    public int CornerRadius => GetThemeStylebox("normal") is StyleBoxFlat box ? box.CornerRadiusTopLeft : 0;
    public bool IsPressedVisual => _pressedVisual;

    public new string Text
    {
        get => _label.Text;
        set
        {
            string text = value ?? string.Empty;
            if (_label.Text != text)
            {
                _label.Text = text;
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

        _label.ThemeTypeVariation = options.TextStyle.Variation;
        _label.HorizontalAlignment = options.TextStyle.Alignment;
        _label.Text = text ?? string.Empty;

        float rightPad = options.Padding;
        bool hasHotkey = !string.IsNullOrEmpty(options.Hotkey);
        _badge.Visible = hasHotkey;
        if (hasHotkey)
        {
            _badge.Key = options.Hotkey!;
            _badge.OffsetRight = -options.Padding;
            rightPad += BadgeReserve;
        }

        float leftPad = hasHotkey ? Mathf.Max(options.Padding, rightPad) : options.Padding;
        _label.OffsetLeft = leftPad;
        _label.OffsetRight = -rightPad;

        if (onClick != null)
        {
            Pressed += onClick;
        }
    }

    /// <summary>Shows a centred icon instead of the label.</summary>
    public void ShowIcon(Texture2D? texture, float size, Color tint)
    {
        _label.Visible = false;
        _iconRect.Visible = true;
        _iconRect.Texture = texture;
        _iconRect.Modulate = tint;
        _iconRect.CustomMinimumSize = new Vector2(size, size);
        _iconRect.OffsetLeft = -size * 0.5f;
        _iconRect.OffsetRight = size * 0.5f;
        _iconRect.OffsetTop = -size * 0.5f;
        _iconRect.OffsetBottom = size * 0.5f;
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
        _pressedVisual = pressed;
        _content.OffsetTop = pressed ? PressOffset : 0f;
        _content.OffsetBottom = pressed ? PressOffset : 0f;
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
