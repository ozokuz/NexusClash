using Godot;
using NexusClash.Match;
using NexusClash.Ui.Hud.Statecraft;
using NexusClash.Ui.Hud.Trade;
using NexusClash.Ui.Kit;

namespace NexusClash.Ui.Hud;

/// <summary>Offers in the HUD: the button and the panel where the player makes them, and the card of an offer to the player, with that of a vote all are called to below it. The panel stands where the selection does, so one closes the other.</summary>
public sealed partial class ArenaHudController
{
    private const float TradeMargin = 14f;

    [Export] private TradePanel _trade = null!;
    [Export] private OfferCard _offerCard = null!;
    [Export] private AssemblyCard _assemblyCard = null!;
    [Export] private UiButton _tradeButton = null!;

    public TradePanel Trade => _trade;
    public OfferCard OfferCard => _offerCard;
    public AssemblyCard AssemblyCard => _assemblyCard;
    public UiButton TradeButton => _tradeButton;

    private void MakeRoomForTrade()
    {
        _tradeButton.Pressed += _trade.Toggle;
        _trade.Opened += () => _selectionManager?.Clear();
        _selectionView.MarketPostBar.TradeAsked += () =>
        {
            if (!_trade.IsOpen)
            {
                _trade.Toggle();
            }
        };
        UiKit.AddTooltip(_tradeButton, new TooltipContent
        {
            Title = "Trade",
            Body = "Offer another Side Goods for Goods, or places in a Shelter while an Omen is on. Goods travel by Cart.",
        });
        _trade.ItemRectChanged += PlaceTrade;
    }

    private void BindTrade(MatchController? match)
    {
        _trade.Bind(match);
        _offerCard.Bind(match);
        _assemblyCard.Bind(match);
    }

    /// <summary>The button is there where anybody trades, and the panel goes when something is selected.</summary>
    private void RefreshTrade()
    {
        UiKit.SetActive(_tradeButton, _trade.Offers is { Partners.Count: > 0 });
        if (_trade.IsOpen && _selectionManager is { } selection && (selection.HasUnitSelection || selection.HasBuildingSelection))
        {
            _trade.Close();
        }
    }

    /// <summary>Puts the panel under the Stockpile bar, or under the clock where that is out of the way, and as high as fits above the Build bar.</summary>
    private void PlaceTrade()
    {
        if (!_trade.Visible)
        {
            return;
        }

        UiPanel bar = _stockpileBar.Panel;
        float left = _hudRoot.Size.X - TradeMargin - _trade.Size.X;
        float clock = _matchTimer.GetGlobalRect().End.Y + HintGap;
        float top = bar.Visible && bar.GetGlobalRect().End.X > left ? Mathf.Max(clock, bar.GetGlobalRect().End.Y + HintGap) : clock;
        _trade.Room = _buildBar.Panel.GetGlobalRect().Position.Y - HintGap - top;
        MoveTo(_trade, new Vector2(-TradeMargin - _trade.Size.X, top));
    }
}
