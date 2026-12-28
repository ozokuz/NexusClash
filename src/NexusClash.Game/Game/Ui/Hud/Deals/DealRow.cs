using System;
using Godot;
using NexusClash.Ui.Kit;

namespace NexusClash.Ui.Hud.Deals;

/// <summary>One line of the panel with the contracts, authored in deal_row.tscn: whose it is, a Good, what it is about, what it pays, and a button when there is something to do.</summary>
public sealed partial class DealRow : HBoxContainer
{
    [Export] private Label _who = null!;
    [Export] private TextureRect _icon = null!;
    [Export] private Label _text = null!;
    [Export] private Label _pay = null!;
    [Export] private UiButton _button = null!;

    private Action? _asked;

    public string WhoText => _who.Text;
    public string Text => _text.Text;
    public UiButton Button => _button;

    public override void _Ready() => _button.Pressed += () => _asked?.Invoke();

    /// <param name="who">The name in front; empty for none.</param>
    /// <param name="action">What the button says; empty for no button.</param>
    /// <param name="asked">What the button does; null while it can't be done.</param>
    public void ShowDeal(string who, Color colour, Texture2D? icon, string text, string pay, string action, Action? asked)
    {
        UiKit.SetActive(_who, who.Length > 0);
        UiKit.SetText(_who, who);
        _who.SelfModulate = colour;
        _icon.Texture = icon;
        UiKit.SetText(_text, text);
        UiKit.SetText(_pay, pay);
        UiKit.SetActive(_button, action.Length > 0);
        _button.Text = action;
        _button.Interactable = asked != null;
        _asked = asked;
    }
}
