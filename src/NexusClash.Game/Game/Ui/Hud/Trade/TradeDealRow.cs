using System;
using Godot;
using NexusClash.Ui.Kit;

namespace NexusClash.Ui.Hud.Trade;

/// <summary>An open offer, a deal or places for guests in the trade panel, authored in trade_deal_row.tscn: what it is, how far it is, and the button that ends it.</summary>
public sealed partial class TradeDealRow : HBoxContainer
{
    [Export] private Label _what = null!;
    [Export] private Label _state = null!;
    [Export] private UiButton _button = null!;

    private Action? _asked;

    public string WhatText => _what.Text;
    public string StateText => _state.Text;
    public UiButton Button => _button;

    public override void _Ready() => _button.Pressed += () => _asked?.Invoke();

    /// <param name="action">What the button says; empty for no button.</param>
    public void ShowRow(Color colour, string what, string state, string action, Action? asked)
    {
        UiKit.SetText(_what, what);
        _what.SelfModulate = colour;
        UiKit.SetText(_state, state);
        UiKit.SetActive(_button, action.Length > 0);
        _button.Text = action;
        _asked = asked;
    }
}
