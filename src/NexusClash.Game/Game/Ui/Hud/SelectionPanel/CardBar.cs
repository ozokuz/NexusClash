using System.Collections.Generic;
using System.Linq;
using Godot;
using NexusClash.Cards;
using NexusClash.Match;
using NexusClash.Simulation;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Economy;
using NexusClash.Simulation.Orders;
using NexusClash.Simulation.Views;
using NexusClash.Ui.Hud.Schemes;
using NexusClash.Ui.Kit;

namespace NexusClash.Ui.Hud.SelectionPanel;

/// <summary>What the Info card adds for a building with cards in play on it, authored in card_bar.tscn: its Side's Patents that have to do with it included: what each does and for how long, and paying to end one where that can be done.</summary>
public sealed partial class CardBar : VBoxContainer
{
    [Export] private Label _statusLabel = null!;
    [Export] private UiButton _buyOffButton = null!;

    private BuildingView? _building;
    private MatchController? _match;

    public string StatusText => Visible ? _statusLabel.Text : string.Empty;
    public UiButton BuyOffButton => _buyOffButton;

    /// <summary>Shows the cards the viewer sees on <paramref name="building"/>, or hides the bar without any.</summary>
    public void Refresh(BuildingView building, MatchController? match)
    {
        CardView[] cards = match?.LastView is MatchView view ? [.. view.Cards.Where(card => card.Target.Building == building.Id || ShowsAt(match, card, building))] : [];
        if (match == null || cards.Length == 0)
        {
            Clear();
            return;
        }

        _building = building;
        _match = match;
        List<string> lines = [];
        SchemeDefinition? toEnd = null;
        foreach (CardView card in cards)
        {
            if (MatchConfig.FindCard(card.Card) is CardDefinition definition)
            {
                lines.Add(SchemesText.Status(definition, card));
            }

            toEnd ??= card.IsWorking && MatchConfig.FindScheme(card.Card) is { BuyOffCredits: > 0 } scheme ? scheme : null;
        }

        UiKit.SetText(_statusLabel, string.Join("\n", lines));
        bool canEnd = toEnd != null && match.ControlledSide == building.Side;
        UiKit.SetActive(_buyOffButton, canEnd);
        if (canEnd)
        {
            _buyOffButton.Text = $"{toEnd!.BuyOffText} ({toEnd.BuyOffCredits} Credits)";
            _buyOffButton.Interactable = match.LastView!.SideOf(match.OwnerOf(building.Side))?.Books is { } books && books.SpendingRoom >= Credits.Of(toEnd.BuyOffCredits);
        }

        UiKit.SetActive(this, true);
    }

    /// <summary>A card on a whole Side shows at the buildings that have to do with it, and at those of its Branches.</summary>
    private static bool ShowsAt(MatchController match, CardView card, BuildingView building) =>
        card.Target.Side is SideId side && match.OwnerOf(side) == match.OwnerOf(building.Side) && match.Definitions is MatchDefinitions definitions
        && definitions.ModeOrDefault(match.Config.Mode).Economy?.FindCard(card.Card) is CardRecord record && record.Effects.Any(effect => effect.ShowsAt(definitions.GetBuilding(building.Definition), definitions));

    /// <summary>Hides the bar and forgets the building.</summary>
    public void Clear()
    {
        _building = null;
        _match = null;
        UiKit.SetActive(this, false);
    }

    /// <summary>Connected to the button that ends a card for Credits.</summary>
    public void OnBuyOffPressed()
    {
        if (_building is BuildingView building)
        {
            HudOrders.Give(this, _match, MatchOrder.BuyOffScheme(building.Side, building.Id));
        }
    }
}
