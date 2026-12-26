using System.Collections.Generic;
using System.Linq;
using Godot;
using NexusClash.Match;
using NexusClash.Simulation.Views;
using NexusClash.Ui.Kit;

namespace NexusClash.Ui.Hud.SelectionPanel;

/// <summary>
/// What research in Survival, Exploration and Statecraft lets the player do at a building, authored in settlement_bar.tscn, or about others, in statecraft_bar.tscn: a line that everyone who sees the building can read, and a
/// button for each thing its player can do there now (<see cref="SettlementActions"/>).
/// </summary>
public sealed partial class SettlementBar : VBoxContainer
{
    [Export] private Label _status = null!;
    [Export] private GridContainer _buttonGrid = null!;
    [Export] private UiButton[] _buttons = [];

    /// <summary>The most letters on a button that still fit when two or three stand side by side. A longer one gets a row of its own.</summary>
    [Export] private int _lettersOfTwo = 20;
    [Export] private int _lettersOfThree = 14;

    /// <summary>True for the bar of what Sides do about each other (<see cref="StatecraftActions"/>), which offers something at buildings of rivals too.</summary>
    [Export] private bool _isOfStatecraft;

    private IReadOnlyList<BarAction> _actions = [];
    private MatchController? _match;

    public string StatusText => Visible && _status.Visible ? _status.Text : string.Empty;

    /// <summary>What it offers now, in the order of its buttons.</summary>
    public IReadOnlyList<BarAction> Actions => Visible ? _actions : [];

    public UiButton ButtonOf(int index) => _buttons[index];

    public override void _Ready()
    {
        for (int i = 0; i < _buttons.Length; i++)
        {
            int index = i;
            _buttons[i].Pressed += () => Press(index);
            UiKit.AddTooltip(_buttons[i], () => index < _actions.Count
                ? new TooltipContent { Title = _actions[index].Text, Body = _actions[index].Body, Warning = _actions[index].Warning }
                : new TooltipContent());
        }
    }

    /// <summary>Says what goes on at <paramref name="building"/>, and offers what the player can do about it when they <paramref name="controls"/> it. Hides without anything of that.</summary>
    public void Refresh(BuildingView building, MatchController? match, bool controls)
    {
        _match = match;
        string status = match == null ? string.Empty : _isOfStatecraft ? StatecraftText.Of(building, match) : building.IsRemembered ? string.Empty : SettlementText.Of(building, match);
        UiKit.SetActive(_status, status.Length > 0);
        UiKit.SetText(_status, status);
        _actions = _isOfStatecraft ? match == null ? [] : StatecraftActions.Of(building, match, controls)
            : !controls || building.IsRemembered || match == null ? [] : SettlementActions.Of(building, match);
        for (int i = 0; i < _buttons.Length; i++)
        {
            UiKit.SetActive(_buttons[i], i < _actions.Count);
            if (i < _actions.Count)
            {
                _buttons[i].Text = _actions[i].Text;
                _buttons[i].Interactable = _actions[i].Warning == null;
                _buttons[i].ThemeTypeVariation = _actions[i].IsOn ? UiStyles.HudSmallAmberButton : UiStyles.HudSmallButton;
            }
        }

        int letters = _actions.Select(action => action.Text.Length).DefaultIfEmpty().Max();
        _buttonGrid.Columns = letters <= _lettersOfThree ? 3 : letters <= _lettersOfTwo ? 2 : 1;
        UiKit.SetActive(_buttonGrid, _actions.Count > 0);
        UiKit.SetActive(this, status.Length > 0 || _actions.Count > 0);
    }

    /// <summary>Hides the bar and forgets the building.</summary>
    public void Clear()
    {
        (_actions, _match) = ([], null);
        UiKit.SetActive(this, false);
    }

    private void Press(int index)
    {
        if (index < _actions.Count)
        {
            HudOrders.Give(this, _match, _actions[index].Order);
        }
    }
}
