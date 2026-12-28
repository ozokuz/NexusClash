using Godot;
using NexusClash.App;
using NexusClash.Match;
using NexusClash.Simulation;
using NexusClash.Ui.Hud.Panels;
using NexusClash.Ui.Hud.Statecraft;
using NexusClash.Ui.Hud.Trade;

namespace NexusClash.Ui.Hud;

/// <summary>Trade in the HUD, in one panel: the offer somebody makes the player, the vote all are called to, and below them where the player makes offers.</summary>
public sealed partial class ArenaHudController
{
    [Export] private TradePanel _trade = null!;
    [Export] private OfferCard _offerCard = null!;
    [Export] private AssemblyCard _assemblyCard = null!;

    public TradePanel Trade => _trade;
    public OfferCard OfferCard => _offerCard;
    public AssemblyCard AssemblyCard => _assemblyCard;

    private void ListenForTrade()
    {
        _selectionView.MarketPostBar.TradeAsked += () => _panels.Open(HudPanelTable.Trade);
        _alarms.DealPicked += other =>
        {
            NexusClashAudio.PlayCue(this, AudioCue.UiClick);
            OpenTradeWith(other);
        };
    }

    private void OpenTradeWith(SideId partner)
    {
        _trade.Pick(partner);
        _panels.Open(HudPanelTable.Trade);
    }

    private void BindTrade(MatchController? match)
    {
        _trade.Bind(match);
        _offerCard.Bind(match);
        _assemblyCard.Bind(match);
    }

    /// <summary>The panel is there where anybody trades or votes. What the cards take of its height, the offers scroll in the rest of.</summary>
    private void RefreshTrade()
    {
        bool isOver = _boundMatch?.HasMatchEnded != false;
        _panels[HudPanelTable.Trade].IsAvailable = !isOver && (_trade.Offers is { Partners.Count: > 0 } || _offerCard.Visible || _assemblyCard.Visible);
        float cards = 0f;
        foreach (Control card in new Control[] { _offerCard, _assemblyCard })
        {
            cards += card.Visible ? card.GetCombinedMinimumSize().Y + PanelGap : 0f;
        }

        _trade.Room = CardRoom() - cards;
    }
}
