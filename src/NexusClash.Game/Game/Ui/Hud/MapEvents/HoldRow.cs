using System;
using Godot;
using NexusClash.MapEvents;
using NexusClash.Match;
using NexusClash.Player;
using NexusClash.Simulation.Events.Effects;
using NexusClash.Simulation.Events.Contests;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Economy;
using NexusClash.Simulation.Events;
using NexusClash.Ui.Hud.Market;
using NexusClash.Ui.Kit;

namespace NexusClash.Ui.Hud.MapEvents;

/// <summary>One hold on a <see cref="FillHoldsBoard"/>, authored in hold_row.tscn: its Good, who filled how much of it, what the next crate pays once it is full, and a button that sends the selected Workers.</summary>
public sealed partial class HoldRow : HBoxContainer
{
    [Export] private TextureRect _icon = null!;
    [Export] private Label _good = null!;
    [Export] private HoldBar _bar = null!;
    [Export] private Label _count = null!;
    [Export] private Label _pay = null!;
    [Export] private UiButton _send = null!;

    private HumanPlayerInput? _input;
    private DefinitionId _wanted;

    public string GoodName => _good.Text;
    public string CountText => _count.Text;
    public string PayText => _pay.Text;
    public HoldBar Bar => _bar;
    public UiButton SendButton => _send;

    public override void _Ready() => UiKit.AddTooltip(_send, () => new TooltipContent
    {
        Title = $"Send {_good.Text}",
        Body = "The selected Workers carry it there from your Stockpile, trip after trip, until the hold is full or you have no more. A right-click on the hold does the same.",
    });

    public void Show(HoldView hold, PayPerCrate? pay, MatchController match, HumanPlayerInput? input)
    {
        ArgumentNullException.ThrowIfNull(hold);
        ArgumentNullException.ThrowIfNull(match);
        (_input, _wanted) = (input, hold.Good);
        _icon.Texture = match.Config.GetGoodDefinition(hold.Good)?.Icon;
        UiKit.SetText(_good, match.Config.Goods.GetDisplayName(hold.Good));
        UiKit.SetText(_count, $"{hold.Count}/{hold.Room}");
        _bar.Show(hold, pay);
        bool isFull = hold.Count >= hold.Room;
        int perMille = pay?.PerMilleOf(hold.Count) ?? 1000;
        UiKit.SetText(_pay, isFull ? "full" : $"next {CreditsText.Exact(new Credits(hold.Price.Hundredths * perMille / 1000))}");
        _pay.ThemeTypeVariation = (!isFull && perMille > 1000 ? UiTextStyle.SmallBoldAmber : UiTextStyle.SmallMuted).Variation;
        UiKit.SetActive(_send, input != null);
        _send.Interactable = !isFull;
    }

    private void OnSendPressed() => _input?.DoAtEvent(new BringWork(_wanted));
}
