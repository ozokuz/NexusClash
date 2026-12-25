using System;
using Godot;
using NexusClash.Cards;
using NexusClash.Ui.Kit;

namespace NexusClash.Ui.Hud.Schemes;

/// <summary>A place for a Scheme on the stall or in a pocket, authored in scheme_button.tscn: its icon with a word beside it, or only the word while the place is empty.</summary>
public sealed partial class SchemeButton : MarginContainer
{
    [Export] private UiButton _button = null!;
    [Export] private Control _mask = null!;
    [Export] private TextureRect _icon = null!;

    private Action? _asked;
    private TooltipContent _tooltip = new();

    public UiButton Button => _button;

    /// <summary>The Scheme it shows; null while the place is empty.</summary>
    public SchemeDefinition? Scheme { get; private set; }

    public override void _Ready() => UiKit.AddTooltip(_button, () => _tooltip);

    /// <param name="scheme">What is there; null for nothing.</param>
    /// <param name="text">The word beside it.</param>
    /// <param name="price">What it costs, for the tooltip; null when that is no question.</param>
    /// <param name="isPicked">Whether it waits for its building.</param>
    /// <param name="asked">What a click does; null while it can't be clicked.</param>
    public void ShowScheme(SchemeDefinition? scheme, string text, string? price, bool isPicked, Action? asked)
    {
        Scheme = scheme;
        _asked = asked;
        UiKit.SetActive(_mask, scheme != null);
        _icon.Texture = scheme?.Card?.Icon;
        _button.Text = text;
        _button.Interactable = asked != null;
        _button.ThemeTypeVariation = isPicked ? UiStyles.HudSmallAmberButton : UiStyles.HudSmallButton;
        _tooltip = scheme?.Card is not CardDefinition card
            ? new TooltipContent { Title = "Sold", Body = "Another Scheme comes here in a moment." }
            : new TooltipContent { Title = card.DisplayName, Body = $"{card.Describe()}\n{scheme.DescribeAnswer()}", Credits = price };
    }

    /// <summary>Connected to the button's pressed signal in scheme_button.tscn.</summary>
    public void OnPressed() => _asked?.Invoke();
}
