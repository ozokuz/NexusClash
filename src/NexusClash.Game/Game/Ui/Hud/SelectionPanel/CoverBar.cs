using System.Collections.Generic;
using System.Linq;
using Godot;
using NexusClash.Cards;
using NexusClash.Match;
using NexusClash.Simulation;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Economy;
using NexusClash.Simulation.Goods;
using NexusClash.Simulation.Orders;
using NexusClash.Simulation.Views;
using NexusClash.Ui.Hud.Shocks;
using NexusClash.Ui.Kit;

namespace NexusClash.Ui.Hud.SelectionPanel;

/// <summary>What the Info card adds for a building that a shock slows or may slow, authored in cover_bar.tscn: what it does to it and until when, and Covering it for one of the Goods that takes.</summary>
public sealed partial class CoverBar : VBoxContainer
{
    [Export] private Label _statusLabel = null!;
    [Export] private Container _prices = null!;
    [Export] private PackedScene _buttonScene = null!;

    private readonly List<UiButton> _buttons = [];
    private BuildingView? _building;
    private MatchController? _match;
    private ShocksRecord? _rules;

    public string StatusText => Visible ? _statusLabel.Text : string.Empty;

    /// <summary>A button for each Good that Covers it, in their authored order; none for a building the player can't Cover.</summary>
    public IReadOnlyList<UiButton> PriceButtons => _prices.Visible ? _buttons : [];

    /// <summary>Shows what a shock does to <paramref name="building"/>, or hides the bar when none does anything or it is Covered.</summary>
    public void Refresh(BuildingView building, MatchController? match)
    {
        if (match is not { Definitions: MatchDefinitions definitions, LastView: { Shocks: ShocksView shocks } view }
            || definitions.ModeOrDefault(match.Config.Mode).Economy?.Shocks is not ShocksRecord rules
            || view.Cards.Any(card => card.Target.Building == building.Id && card.Card == rules.Cover.Id))
        {
            Clear();
            return;
        }

        bool isOwn = match.ControlledSeat != null && match.Controls(building.Side);
        ShockDefinition? here = shocks.Current is ShockView current ? Hitting(current.Shock, building, match, definitions) : null;
        ShockDefinition? coming = isOwn && shocks.Forecast is ForecastView forecast ? Hitting(forecast.Shock, building, match, definitions) : null;
        if (here == null && coming == null)
        {
            Clear();
            return;
        }

        _building = building;
        _match = match;
        _rules = rules;
        List<string> lines = [];
        if (here != null)
        {
            string does = (shocks.Current!.IsHard ? here.Hard : here.Mild).Select(each => each.Card?.StatusText).FirstOrDefault(text => !string.IsNullOrEmpty(text)) ?? here.DisplayName;
            lines.Add($"{does} for {ShockText.Clock(shocks.Current.SecondsLeft)}");
        }

        if (coming != null)
        {
            lines.Add($"{coming.DisplayName} slows or stops it in {ShockText.Clock(shocks.Forecast!.HitsInSeconds)}");
        }

        UiKit.SetText(_statusLabel, string.Join('\n', lines));
        UiKit.SetActive(_prices, isOwn);
        if (isOwn)
        {
            ShowPrices(match, view.SideOf(building.Side)?.Goods, rules);
        }

        UiKit.SetActive(this, true);
    }

    /// <summary>Hides the bar and forgets the building.</summary>
    public void Clear()
    {
        _building = null;
        _match = null;
        UiKit.SetActive(this, false);
    }

    private void ShowPrices(MatchController match, GoodAmounts? stock, ShocksRecord rules)
    {
        for (int i = 0; i < rules.CoverPrices.Count; i++)
        {
            if (i == _buttons.Count)
            {
                int index = i;
                UiButton added = _buttonScene.Instantiate<UiButton>();
                added.ThemeTypeVariation = "HudSmallAmberButton";
                added.SizeFlagsHorizontal = SizeFlags.ExpandFill;
                added.CustomMinimumSize = new Vector2(0f, 34f);
                added.Pressed += () => CoverWith(index);
                _prices.AddChild(added);
                _buttons.Add(added);
            }

            GoodAmount price = rules.CoverPrices[i];
            _buttons[i].Text = $"Cover: {price.Amount} {match.Config.Goods.GetDisplayName(price.Good)}";
            _buttons[i].Interactable = (stock?[price.Good] ?? 0) >= price.Amount;
        }
    }

    private void CoverWith(int index)
    {
        if (_building is BuildingView building && _rules != null)
        {
            HudOrders.Give(this, _match, MatchOrder.CoverBuilding(building.Side, building.Id, _rules.CoverPrices[index].Good));
        }
    }

    private static ShockDefinition? Hitting(DefinitionId id, BuildingView building, MatchController match, MatchDefinitions definitions) =>
        definitions.Environments.FirstOrDefault(world => world.Id.Value == match.Config.PlayedEnvironment.Id)?.Shocks.FirstOrDefault(each => each.Id == id) is ShockRecord shock
            && ShockSources.MayHit(shock, building, definitions) ? MatchConfig.FindShock(id) : null;
}
