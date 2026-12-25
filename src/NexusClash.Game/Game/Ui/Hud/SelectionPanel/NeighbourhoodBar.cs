using System.Collections.Generic;
using System.Linq;
using Godot;
using NexusClash.App;
using NexusClash.Match;
using NexusClash.Simulation;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Economy;
using NexusClash.Simulation.Goods;
using NexusClash.Simulation.Matches;
using NexusClash.Simulation.Orders;
using NexusClash.Simulation.Views;
using NexusClash.Systems.Lan;
using NexusClash.Systems.Orders;
using NexusClash.Ui.Kit;

namespace NexusClash.Ui.Hud.SelectionPanel;

/// <summary>
/// What the Info card of the player's own building adds in a mode with these rules, authored in neighbourhood_bar.tscn: making it Bigger, and
/// the trades over the fence with whoever's building stands beside it, each offered, agreed to or ended with one click.
/// </summary>
public sealed partial class NeighbourhoodBar : VBoxContainer
{
    [Export] private UiButton _biggerButton = null!;
    [Export] private Label _biggerCost = null!;
    [Export] private VBoxContainer _trades = null!;
    [Export] private PackedScene _tradeScene = null!;

    private readonly List<UiButton> _tradeButtons = [];
    private ValueList<FenceView> _listed = [];
    private BuildingView? _building;
    private MatchController? _match;

    public bool IsShown => Visible;
    public UiButton BiggerButton => _biggerButton;
    public string BiggerCostText => _biggerCost.Visible ? _biggerCost.Text : string.Empty;

    /// <summary>The buttons for trades over the fence: one for each trade, and after one a rival offers a second that declines it.</summary>
    public IReadOnlyList<UiButton> TradeButtons => _tradeButtons;

    /// <summary>Shows what the player can do about <paramref name="building"/>, or hides the bar when that is nothing.</summary>
    public void Refresh(BuildingView building, MatchController? match)
    {
        if (match is not { LastView: MatchView view, Definitions: MatchDefinitions definitions, ControlledSide: SideId side }
            || building.Side != side || building.IsRemembered || building.IsUnderConstruction != false || building.IsDeconstructing == true
            || definitions.ModeOrDefault(match.Config.Mode).Economy is not EconomyRecord economy)
        {
            Clear();
            return;
        }

        _building = building;
        _match = match;
        ShowBigger(economy.Bigger, definitions.GetBuilding(building.Definition), view.SideOf(side));
        ShowTrades([.. view.Fences.Where(fence => fence.Maker == building.Id || fence.User == building.Id)], view);
        UiKit.SetActive(this, _biggerButton.Visible || _tradeButtons.Count > 0);
    }

    /// <summary>Hides the bar and forgets the building.</summary>
    public void Clear()
    {
        _building = null;
        _match = null;
        UiKit.SetActive(this, false);
    }

    /// <summary>Connected to the Bigger button.</summary>
    public void OnBiggerPressed()
    {
        if (_building is BuildingView building)
        {
            Give(MatchOrder.MakeBigger(building.Side, building.Id));
        }
    }

    private void ShowBigger(BiggerRecord? rule, BuildingRecord record, SideView? own)
    {
        bool canGrow = rule != null && record.CanBeBigger && _building!.Bigger == null;
        UiKit.SetActive(_biggerButton, canGrow);
        UiKit.SetActive(_biggerCost, canGrow);
        if (!canGrow)
        {
            return;
        }

        GoodAmounts goods = rule!.GoodsFor(record);
        _biggerButton.Text = $"Make Bigger (×{rule.Times} in and out)";
        _biggerButton.Interactable = own?.Goods is GoodAmounts stored && stored.Covers(goods) && own.Books is { } books && books.SpendingRoom >= Credits.Of(rule.Credits);
        UiKit.SetText(_biggerCost, $"{rule.Credits} Credits, {_match!.Config.Goods.FormatMissing(goods, default)}  •  closed for {rule.Seconds}s");
    }

    private void ShowTrades(ValueList<FenceView> now, MatchView view)
    {
        if (now != _listed)
        {
            foreach (UiButton old in _tradeButtons)
            {
                _trades.RemoveChild(old);
                old.QueueFree();
            }

            _tradeButtons.Clear();
            _listed = now;
            foreach (FenceView fence in now)
            {
                Add(() => Press(fence, isYes: true));
                if (IsOfferedToMe(fence))
                {
                    Add(() => Press(fence, isYes: false));
                }
            }
        }

        // The price in the text moves all the time.
        int next = 0;
        foreach (FenceView fence in now)
        {
            bool isSale = fence.Maker == _building!.Id;
            SideId other = view.TryGetBuilding(isSale ? fence.User : fence.Maker, out BuildingView beside) ? beside.Side : fence.OfferedBy;
            string trade = NeighbourhoodText.Trade(fence, isSale, other, view.Market, _match!.Config.Goods);
            UiButton button = _tradeButtons[next++];
            button.Text = fence.State switch
            {
                FenceState.Possible => $"Offer to {trade}",
                FenceState.Running => $"Stop: {trade}",
                _ => IsOfferedToMe(fence) ? $"Agree to {trade}" : $"Withdraw offer to {trade}",
            };
            button.ThemeTypeVariation = fence.State == FenceState.Running || IsOfferedToMe(fence) ? UiStyles.HudSmallAmberButton : UiStyles.HudSmallButton;
            if (IsOfferedToMe(fence))
            {
                _tradeButtons[next++].Text = "Decline";
            }
        }
    }

    private bool IsOfferedToMe(FenceView fence) => fence.State == FenceState.Offered && fence.OfferedBy != _building!.Side;

    private void Add(System.Action pressed)
    {
        UiButton button = _tradeScene.Instantiate<UiButton>();
        _trades.AddChild(button);
        button.Pressed += pressed;
        _tradeButtons.Add(button);
    }

    private void Press(FenceView fence, bool isYes)
    {
        if (_building is not BuildingView building)
        {
            return;
        }

        bool agrees = isYes && (fence.State == FenceState.Possible || IsOfferedToMe(fence));
        Give(agrees
            ? MatchOrder.AgreeFence(building.Side, fence.Maker, fence.User, fence.Good)
            : MatchOrder.EndFence(building.Side, fence.Maker, fence.User, fence.Good));
    }

    private void Give(MatchOrder order)
    {
        if (_match is not MatchController match || LanSession.From(this) is { IsLanMatch: true, IsGameplayReady: false })
        {
            return;
        }

        NexusClashAudio.PlayCue(this, AudioCue.UiClick);
        match.Submit(order, outcome => match.ReportRefusal(OrderRejectionText.Format(outcome)));
    }
}
