using Godot;
using NexusClash.Simulation.Views;

namespace NexusClash.World;

/// <summary>The Exchange in the middle of the Map with what stands round it: the contract board, and the stall of the Back Market and the Auction House in a mode that has them.</summary>
public sealed partial class ExchangeVisual : Node3D
{
    [Export] private Node3D _backMarket = null!;
    [Export] private Node3D _auctionHouse = null!;

    public bool HasBackMarket => _backMarket.Visible;
    public bool HasAuctionHouse => _auctionHouse.Visible;

    public void Begin(MatchView view)
    {
        Position = view.Market!.Exchange!.Position.ToGodot();
        _backMarket.Visible = view.BackMarket != null;
        _auctionHouse.Visible = view.AuctionHouse != null;
    }
}
