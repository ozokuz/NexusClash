using Godot;
using NexusClash.Match;
using NexusClash.Simulation.Goods;

namespace NexusClash.Ui.Hud;

/// <summary>Follows the own Side's Goods for the Stockpile bar and the build bar.</summary>
public sealed partial class ArenaHudController
{
    private GoodAmounts? _shownGoods;

    /// <summary>Redraws what shows the own Side's Goods when they changed; the Goods raise no events, so this polls.</summary>
    private void RefreshGoods()
    {
        GoodAmounts? goods = PlayerStockpileAmounts();
        if (goods.Equals(_shownGoods))
        {
            return;
        }

        _shownGoods = goods;
        _stockpileBar?.Refresh();
        RefreshBuildMenuVisuals();
    }

    private MatchController? GoodsMatch() => _boundMatch ?? MatchController.FindFor(this);

    private GoodAmounts? PlayerStockpileAmounts()
    {
        MatchController? match = GoodsMatch();
        if (_playerSide == null || match == null || !GodotObject.IsInstanceValid(match) || !match.IsInitialized)
        {
            return null;
        }

        return match.LastView?.SideOf(_playerSide.Side)?.Goods;
    }
}
