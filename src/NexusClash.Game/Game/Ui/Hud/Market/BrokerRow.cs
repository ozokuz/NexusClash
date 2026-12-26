using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using NexusClash.Match;
using NexusClash.Simulation;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Economy;
using NexusClash.Simulation.Orders;
using NexusClash.Simulation.Views;
using NexusClash.Ui.Kit;

namespace NexusClash.Ui.Hud.Market;

/// <summary>What the player's Broker's Office offers in the panel of a Good: a loan of it, and which rival's lines to read. Hidden without a finished one.</summary>
public sealed partial class BrokerRow : Node
{
    [Export] private Control _row = null!;
    [Export] private UiButton _borrow = null!;
    [Export] private Label _terms = null!;
    [Export] private UiButton _rival = null!;

    private readonly List<UiButton> _rivals = [];
    private MarketGood? _shown;

    /// <summary>Raised with an Order about the shown Good.</summary>
    public event Action<Func<SideId, DefinitionId, MatchOrder>>? OrderAsked;

    public bool IsShown => _row.Visible;
    public UiButton BorrowButton => _borrow;

    /// <summary>A button for each rival, in Seat order.</summary>
    public IReadOnlyList<UiButton> RivalButtons => _rivals;

    public override void _Ready()
    {
        _borrow.Pressed += () => OrderAsked?.Invoke(MatchOrder.BorrowGood);
        Add(_rival);
    }

    public void ShowGood(MarketGood good)
    {
        _shown = good;
        SideView? own = good.IsOwn && good.Sides.Count > 0 ? good.Sides[0] : null;
        UiKit.SetActive(_row, own?.Broker is { HasOffice: true });
        if (own?.Broker is not { HasOffice: true } broker || good.Economy.Brokerage is not BrokerageRecord rules)
        {
            return;
        }

        _borrow.Text = $"Borrow {rules.LoanAmount}";
        _borrow.Interactable = broker.Loan == null && good.CanBuy(own, rules.LoanAmount);
        UiKit.SetText(_terms, broker.Loan != null ? "one loan at a time" : $"deposit {CreditsText.Whole(good.PlainCostOf(rules.LoanAmount))}, {TickerText.Span(rules.ReturnSeconds)}");

        while (_rivals.Count < good.Rivals.Count)
        {
            var more = (UiButton)_rival.Duplicate();
            _row.AddChild(more);
            _row.MoveChild(more, _rivals[^1].GetIndex() + 1);
            Add(more);
        }

        for (int i = 0; i < _rivals.Count; i++)
        {
            UiKit.SetActive(_rivals[i], i < good.Rivals.Count);
            if (i < good.Rivals.Count)
            {
                SideId rival = good.Rivals[i].Side;
                _rivals[i].Text = $"{SideNames.Of(rival)}{(rival == broker.Next ? "..." : string.Empty)}";
                _rivals[i].Interactable = rival != broker.Watched && rival != broker.Next;
            }
        }
    }

    private void Add(UiButton button)
    {
        int index = _rivals.Count;
        _rivals.Add(button);
        button.Pressed += () =>
        {
            if (_shown is MarketGood good && index < good.Rivals.Count)
            {
                SideId rival = good.Rivals[index].Side;
                OrderAsked?.Invoke((side, _) => MatchOrder.WatchRival(side, rival));
            }
        };
    }
}
