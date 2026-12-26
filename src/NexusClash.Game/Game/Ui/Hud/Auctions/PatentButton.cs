using System;
using Godot;
using NexusClash.Cards;
using NexusClash.Match;
using NexusClash.Simulation;
using NexusClash.Simulation.Views;
using NexusClash.Ui.Kit;

namespace NexusClash.Ui.Hud.Auctions;

/// <summary>A Patent somebody owns, authored in patent_button.tscn: its icon over a line in the colour of its owner, with that of whoever has a licence for it beside it.</summary>
public sealed partial class PatentButton : MarginContainer
{
    [Export] private UiButton _button = null!;
    [Export] private TextureRect _icon = null!;
    [Export] private ColorRect _owner = null!;
    [Export] private ColorRect _licensee = null!;

    private Action? _asked;
    private TooltipContent _tooltip = new();

    public UiButton Button => _button;
    public PatentView? Patent { get; private set; }

    public override void _Ready() => UiKit.AddTooltip(_button, () => _tooltip);

    /// <param name="state">Whose it is, for the tooltip.</param>
    /// <param name="isLit">Whether it is open, or waits for an answer of the player.</param>
    /// <param name="asked">What a click does.</param>
    public void ShowPatent(PatentView patent, string state, bool isLit, Action asked)
    {
        Patent = patent;
        _asked = asked;
        CardDefinition? card = MatchConfig.FindCard(patent.Patent);
        _icon.Texture = card?.Icon;
        _owner.Color = SidePaletteResource.Default.Of(patent.Owner).Colour;
        UiKit.SetActive(_licensee, patent.Licensee != null);
        if (patent.Licensee is SideId licensee)
        {
            _licensee.Color = SidePaletteResource.Default.Of(licensee).Colour;
        }

        _button.ThemeTypeVariation = isLit ? UiStyles.HudSmallAmberButton : UiStyles.HudSmallButton;
        _tooltip = new TooltipContent { Title = card?.DisplayName ?? patent.Patent.Value, Body = $"{Schemes.SchemesText.Sentence(state)}.\n{card?.Describe()}" };
    }

    /// <summary>Connected to the button's pressed signal in patent_button.tscn.</summary>
    public void OnPressed() => _asked?.Invoke();
}
