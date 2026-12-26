using Godot;
using NexusClash.Ui.Hud.Flow;

namespace NexusClash.Ui.Hud;

/// <summary>Carts in the HUD: the flow view, and the button in a Depot's panel that draws a line from there.</summary>
public sealed partial class ArenaHudController
{
    [Export] private FlowView _flow = null!;

    public FlowView Flow => _flow;

    private void ListenForLines() => _selectionView.LinesBar.LineAsked += depot => _placementController?.BeginLineFrom(depot);
}
