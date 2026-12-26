using System;
using Godot;
using NexusClash.Ui.Kit;

namespace NexusClash.Ui.Hud.Effects;

/// <summary>One effect in the list, authored in effect_row.tscn: its icon, what and where it is, and its clock. A click looks there.</summary>
public sealed partial class EffectRow : Button
{
    [Export] private TextureRect _icon = null!;
    [Export] private Label _text = null!;
    [Export] private Label _clock = null!;

    private Action? _asked;
    private TooltipContent _tooltip = new();

    public string EffectText => _text.Text;
    public string ClockText => _clock.Text;

    public override void _Ready() => UiKit.AddTooltip(this, () => _tooltip);

    /// <param name="asked">What a click does.</param>
    public void ShowEffect(Texture2D? icon, string text, string clock, TooltipContent tooltip, Action asked)
    {
        _icon.Texture = icon;
        UiKit.SetText(_text, text);
        UiKit.SetText(_clock, clock);
        _tooltip = tooltip;
        _asked = asked;
    }

    /// <summary>Connected to the row's own pressed signal in effect_row.tscn.</summary>
    public void OnPressed() => _asked?.Invoke();
}
