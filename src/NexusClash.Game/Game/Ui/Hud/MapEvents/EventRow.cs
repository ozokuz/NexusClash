using System;
using Godot;
using NexusClash.Match;
using NexusClash.Simulation;
using NexusClash.Ui.Kit;

namespace NexusClash.Ui.Hud.MapEvents;

/// <summary>A button of an <see cref="EventRow"/>, with what it does in words.</summary>
/// <param name="Why">Why it can't be pressed now; empty when it can.</param>
public sealed record EventRowButton(string Text, string Body, Action Pressed, string Why = "");

/// <summary>What an <see cref="EventRow"/> says.</summary>
/// <param name="Side">Whose row it is: shown by a stripe of its colour.</param>
/// <param name="IsDim">True for what no longer matters.</param>
public sealed record EventRowText(string Title, string Text = "", string Value = "", Texture2D? Icon = null, SideId? Side = null, bool IsStrong = false, EventRowButton? Button = null, bool IsDim = false);

/// <summary>One line on the board of a contest, authored in event_row.tscn: an icon or a Side's colour, a title, some words, a value and a button. Any contest that is a list of such lines uses it.</summary>
public sealed partial class EventRow : HBoxContainer
{
    private static readonly Color _dim = new(1f, 1f, 1f, 0.4f);

    [Export] private ColorRect _stripe = null!;
    [Export] private TextureRect _icon = null!;
    [Export] private Label _title = null!;
    [Export] private Label _text = null!;
    [Export] private Label _value = null!;
    [Export] private UiButton _button = null!;

    private EventRowButton? _does;

    public string Title => _title.Text;
    public string Text => _text.Text;
    public string Value => _value.Text;
    public UiButton Button => _button;

    public override void _Ready() => UiKit.AddTooltip(_button, () => new TooltipContent
    {
        Title = _does?.Text,
        Body = _does?.Why.Length > 0 ? $"{_does.Body}\n\n{_does.Why}" : _does?.Body,
    });

    public void Show(EventRowText row)
    {
        ArgumentNullException.ThrowIfNull(row);
        Modulate = row.IsDim ? _dim : Colors.White;
        UiKit.SetActive(_stripe, row.Side != null);
        _stripe.Color = row.Side is SideId side ? SidePaletteResource.Default.Of(side).Colour : Colors.Transparent;
        UiKit.SetActive(_icon, row.Icon != null);
        _icon.Texture = row.Icon;
        UiKit.SetText(_title, row.Title);
        UiKit.SetText(_text, row.Text);
        UiKit.SetText(_value, row.Value);
        _value.ThemeTypeVariation = (row.IsStrong ? UiTextStyle.SmallBoldAmber : UiTextStyle.SmallBold).Variation;
        _does = row.Button;
        UiKit.SetActive(_button, row.Button != null);
        _button.Text = row.Button?.Text ?? string.Empty;
        _button.Interactable = row.Button?.Why.Length == 0;
    }

    private void OnButtonPressed() => _does?.Pressed();
}
