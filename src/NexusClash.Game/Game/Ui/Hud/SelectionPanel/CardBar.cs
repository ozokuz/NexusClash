using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using NexusClash.App;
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

/// <summary>What the Info card adds for a building with cards in play on it, authored in card_bar.tscn: its Side's Patents that have to do with it included: what each does and for how long, and paying to end one where that can be done.
/// What the player's own Patents let it do with the building stands below: move it, or run it without a crew.</summary>
public sealed partial class CardBar : VBoxContainer
{
    [Export] private Label _statusLabel = null!;
    [Export] private UiButton _buyOffButton = null!;
    [Export] private UiButton _moveButton = null!;
    [Export] private UiButton _runButton = null!;

    private BuildingView? _building;
    private MatchController? _match;

    private MatchOrder? _run;

    /// <summary>Raised when the player wants to pick a new place for the building.</summary>
    public event Action<BuildingView>? MoveAsked;

    public string StatusText => Visible ? _statusLabel.Text : string.Empty;
    public UiButton BuyOffButton => _buyOffButton;
    public UiButton MoveButton => _moveButton;
    public UiButton RunButton => _runButton;

    /// <summary>Shows the cards the viewer sees on <paramref name="building"/>, or hides the bar without any.</summary>
    public void Refresh(BuildingView building, MatchController? match)
    {
        CardView[] cards = match?.LastView is MatchView view ? [.. view.Cards.Where(card => card.Target.Building == building.Id || card.Chosen.Contains(building.Id) || ShowsAt(match, card, building))] : [];
        bool canAct = match != null && ShowActions(building, match);
        if (match == null || (cards.Length == 0 && !canAct))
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
                lines.Add(SchemesText.Status(definition, card) + (card.Named is DefinitionId named ? $" ({match.Config.Goods.GetDisplayName(named)})" : string.Empty));
            }

            toEnd ??= card.IsWorking && MatchConfig.FindScheme(card.Card) is { BuyOffCredits: > 0 } scheme ? scheme : null;
        }

        UiKit.SetText(_statusLabel, string.Join("\n", lines));
        UiKit.SetActive(_statusLabel, lines.Count > 0);
        bool canEnd = toEnd != null && match.ControlledSide == building.Side;
        UiKit.SetActive(_buyOffButton, canEnd);
        if (canEnd)
        {
            _buyOffButton.Text = $"{toEnd!.BuyOffText} ({toEnd.BuyOffCredits} Credits)";
            _buyOffButton.Interactable = match.LastView!.SideOf(match.OwnerOf(building.Side))?.Books is { } books && books.SpendingRoom >= Credits.Of(toEnd.BuyOffCredits);
        }

        UiKit.SetActive(this, true);
    }

    /// <summary>Shows the buttons of what the player's Patents let it do with <paramref name="building"/>; false for none.</summary>
    private bool ShowActions(BuildingView building, MatchController match)
    {
        _run = null;
        bool canMove = false;
        if (match is { LastView: MatchView view, Definitions: MatchDefinitions definitions } && match.ControlledSide == building.Side
            && !building.IsRemembered && building.IsUnderConstruction == false && building.IsDeconstructing != true
            && definitions.ModeOrDefault(match.Config.Mode).Economy is EconomyRecord economy)
        {
            BuildingRecord record = definitions.GetBuilding(building.Definition);
            canMove = view.Land != null && record.NeedsClaim && building.Folding == null && building.Upgrade?.IsClosed != true && SideCards.Has<FoldBuildings>(view, economy, building.Side);
            if (RunWithoutCrew.MayRun(record))
            {
                ShowRun(building, match, view, economy);
            }
        }

        UiKit.SetActive(_moveButton, canMove);
        UiKit.SetActive(_runButton, _run != null);
        return canMove || _run != null;
    }

    private void ShowRun(BuildingView building, MatchController match, MatchView view, EconomyRecord economy)
    {
        foreach (CardView card in view.Cards)
        {
            if (card.IsWorking && card.Target.Side is SideId side && match.OwnerOf(side) == match.OwnerOf(building.Side) && economy.FindCard(card.Card)?.EffectOf<RunWithoutCrew>() is RunWithoutCrew run)
            {
                bool isChosen = card.Chosen.Contains(building.Id);
                _run = MatchOrder.ChooseBuilding(building.Side, card.Card, building.Id, !isChosen);
                _runButton.Text = isChosen ? "Give it a crew again" : $"Run without a crew ({card.Chosen.Count} of {run.Buildings} chosen)";
                _runButton.Interactable = isChosen || card.Chosen.Count < run.Buildings;
                return;
            }
        }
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

    /// <summary>Connected to the button that folds the building up to open it elsewhere.</summary>
    public void OnMovePressed()
    {
        if (_building is BuildingView building)
        {
            NexusClashAudio.PlayCue(this, AudioCue.UiClick);
            MoveAsked?.Invoke(building);
        }
    }

    /// <summary>Connected to the button that chooses the building for a Patent, or takes the choice back.</summary>
    public void OnRunPressed()
    {
        if (_run != null)
        {
            HudOrders.Give(this, _match, _run);
        }
    }
}
