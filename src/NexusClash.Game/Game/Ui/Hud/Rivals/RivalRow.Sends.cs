using System;
using Godot;
using NexusClash.Match;
using NexusClash.Simulation;
using NexusClash.Simulation.Economy;
using NexusClash.Ui.Hud.Market;
using NexusClash.Ui.Kit;

namespace NexusClash.Ui.Hud.Rivals;

/// <summary>In the row of the player's partner: buttons that send it Credits. Goods go from the Market's panel of the Good.</summary>
public sealed partial class RivalRow
{
    [Export] private Control _sends = null!;
    [Export] private UiButton _sendFew = null!;
    [Export] private UiButton _sendMany = null!;
    [Export] private int _fewCredits;
    [Export] private int _manyCredits;

    private SideId _receiver;
    private int _feePerMille;
    private Credits _own;

    /// <summary>The player wants to send this Side so many Credits.</summary>
    public event Action<SideId, Credits>? SendAsked;

    /// <summary>The buttons that send the partner Credits, the smaller amount first; none in other rows.</summary>
    public UiButton[] SendButtons => _sends.Visible ? [_sendFew, _sendMany] : [];

    /// <summary>Offers to send <paramref name="receiver"/> some of the player's <paramref name="own"/> Credits, less the fee; null hides it.</summary>
    public void ShowSends(SideId? receiver, Credits own, int feePerMille)
    {
        UiKit.SetActive(_sends, receiver != null);
        if (receiver is SideId partner)
        {
            (_receiver, _own, _feePerMille) = (partner, own, feePerMille);
            _sendFew.Text = $"{_fewCredits}";
            _sendMany.Text = $"{_manyCredits}";
            _sendFew.Interactable = own >= Credits.Of(_fewCredits);
            _sendMany.Interactable = own >= Credits.Of(_manyCredits);
        }
    }

    private void ReadySends()
    {
        Offer(_sendFew, () => _fewCredits);
        Offer(_sendMany, () => _manyCredits);
    }

    private void Offer(UiButton button, Func<int> amount)
    {
        button.Pressed += () => SendAsked?.Invoke(_receiver, Credits.Of(amount()));
        UiKit.AddTooltip(button, () => new TooltipContent
        {
            Title = $"Send {SideNames.Of(_receiver)} {amount()} Credits",
            Body = $"{_feePerMille / 10f:0.#}% of it is lost as a fee. Goods go for free: pick one on the Market.",
            Warning = _own < Credits.Of(amount()) ? "You don't have that many. Nobody borrows for a partner" : null,
        });
    }
}
