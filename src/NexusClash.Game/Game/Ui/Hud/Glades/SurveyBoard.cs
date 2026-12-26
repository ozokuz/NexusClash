using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using NexusClash.Glades;
using NexusClash.Match;
using NexusClash.Player;
using NexusClash.Simulation;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Goods;
using NexusClash.Simulation.Matches;
using NexusClash.Simulation.Views;
using NexusClash.Ui.Kit;

namespace NexusClash.Ui.Hud.Glades;

/// <summary>The Survey parties of a called Glade on a <see cref="GladeCard"/>, authored in survey_board.tscn: who is on the way or there with what, and the Good and how much of it the player's own takes along.</summary>
public sealed partial class SurveyBoard : VBoxContainer
{
    private const int IconWidth = 18;
    private const int Step = 5;

    [Export] private Label _parties = null!;
    [Export] private Control _sendRow = null!;
    [Export] private OptionButton _good = null!;
    [Export] private Label _amountLabel = null!;
    [Export] private UiButton _send = null!;

    private readonly List<DefinitionId> _goods = [];
    private HumanPlayerInput? _input;
    private EntityId _glade;
    private int _amount;
    private int _most = Step;

    public string PartiesText => _parties.Visible ? _parties.Text : string.Empty;
    public OptionButton Good => _good;
    public UiButton SendButton => _send;
    public bool CanSend => _sendRow.Visible;

    /// <summary>Shows the call of <paramref name="glade"/>. The player sends one party to each, so the rest goes once it did.</summary>
    public void Show(GladeView glade, GladesDefinition rules, MatchController match, HumanPlayerInput? input)
    {
        ArgumentNullException.ThrowIfNull(glade);
        ArgumentNullException.ThrowIfNull(rules);
        ArgumentNullException.ThrowIfNull(match);
        _input = input;
        GladeCallView? call = glade.Call;
        UiKit.SetActive(this, call != null && rules.Survey != null);
        if (call == null || rules.Survey == null)
        {
            return;
        }

        if (_glade != glade.Id)
        {
            _glade = glade.Id;
            _most = rules.Survey.CartLoad;
            _amount = _most;
            List(rules, match);
        }

        SideId? side = match.ControlledSeat;
        List<string> lines = [.. call.Parties.Select((party, i) => GladeText.Of(party, i + 1, side, match.Config))];
        if (call.OpenedPerMille is > 0 and < 1000)
        {
            lines.Add($"The first there opens it: {call.OpenedPerMille / 10} %");
        }

        bool canSend = input != null && side != null && call.SecondsLeft > 0f && call.Parties.All(party => party.Side != side) && glade.Content is not { IsOver: true };
        if (canSend && call.Way is SurveyWayView way)
        {
            lines.Add(GladeText.Of(way, side));
        }

        UiKit.SetActive(_parties, lines.Count > 0);
        UiKit.SetText(_parties, string.Join('\n', lines));
        UiKit.SetActive(_sendRow, canSend);
        UiKit.SetText(_amountLabel, _amount.ToString());
    }

    /// <summary>Connected to the buttons round the amount in survey_board.tscn, bound to -1 and 1.</summary>
    public void OnAmountPressed(int by)
    {
        _amount = Mathf.Clamp(_amount + (by * Step), Step, _most);
        UiKit.SetText(_amountLabel, _amount.ToString());
    }

    /// <summary>Connected in survey_board.tscn.</summary>
    public void OnSendPressed()
    {
        if (_good.Selected >= 0 && _good.Selected < _goods.Count)
        {
            _input?.SendSurvey(_glade, _goods[_good.Selected], _amount);
        }
    }

    /// <summary>The Goods that can pay in some Glade of the mode: which of them pays in this one, its sign may tell.</summary>
    private void List(GladesDefinition rules, MatchController match)
    {
        _goods.Clear();
        _goods.AddRange(rules.Catalogue.SelectMany(glade => glade.Choices).SelectMany(choice => choice.Price).SelectMany(price => new[] { price.Good, price.OtherwiseGood })
            .Where(good => good.Length > 0).Distinct().Select(good => new DefinitionId(good)).Where(good => match.Config.Goods.All.Contains(good)));
        _good.Clear();
        foreach (DefinitionId good in _goods)
        {
            _good.AddIconItem(match.Config.Goods.GetIcon(good), match.Config.Goods.GetDisplayName(good));
            _good.GetPopup().SetItemIconMaxWidth(_good.ItemCount - 1, IconWidth);
        }

        // One that lies ready, if any does.
        GoodAmounts own = match.ControlledSeat is SideId side ? match.GoodsOf(side) : default;
        _good.Selected = _goods.Count == 0 ? -1 : Mathf.Max(0, _goods.FindIndex(good => own[good] >= Step));
    }
}
