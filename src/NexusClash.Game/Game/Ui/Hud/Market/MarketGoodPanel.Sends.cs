using Godot;
using NexusClash.Match;
using NexusClash.Simulation;
using NexusClash.Simulation.Orders;
using NexusClash.Ui.Kit;

namespace NexusClash.Ui.Hud.Market;

/// <summary>Sending a partner some of the Good, for free. The row shows only while the player has a partner to send to.</summary>
public sealed partial class MarketGoodPanel
{
    [Export] private Control _sends = null!;
    [Export] private UiButton _sendFew = null!;
    [Export] private UiButton _sendMany = null!;
    [Export] private Label _sendTo = null!;

    private SideId? _partner;

    /// <summary>The buttons that send the partner 1 and 10 of the Good; none without a partner.</summary>
    public UiButton[] SendButtons => _sends.Visible ? [_sendFew, _sendMany] : [];

    private void ReadySends()
    {
        _sendFew.Pressed += () => Send(Few);
        _sendMany.Pressed += () => Send(Many);
    }

    private void ShowSends(MarketGood good)
    {
        _partner = good.IsOwn ? good.Partner : null;
        UiKit.SetActive(_sends, _partner != null);
        if (_partner is SideId partner && good.Sides.Count > 0)
        {
            int stock = good.StockOf(good.Sides[0]);
            _sendFew.Interactable = stock >= Few;
            _sendMany.Interactable = stock >= Many;
            UiKit.SetText(_sendTo, $"to {SideNames.Of(partner)}, for free");
        }
    }

    private void Send(int amount)
    {
        if (_partner is SideId partner)
        {
            Ask((side, good) => MatchOrder.SendGoods(side, partner, good, amount));
        }
    }
}
