using Godot;
using NexusClash.Ui.Hud.Deals;

namespace NexusClash.Ui.Hud;

/// <summary>The contracts and auctions, the Back Market and the forecasts in the HUD, each in a panel of its own.</summary>
public sealed partial class ArenaHudController
{
    [Export] private DealsPanelView _deals = null!;

    public DealsPanelView Deals => _deals;
}
