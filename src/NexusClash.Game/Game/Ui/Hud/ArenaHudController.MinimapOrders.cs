using Godot;

namespace NexusClash.Ui.Hud;

/// <summary>Passes Minimap right-clicks on to the bound player input as move and Attack-move orders.</summary>
public sealed partial class ArenaHudController
{
    private void BindMinimapOrders()
    {
        if (_minimapView == null)
        {
            return;
        }

        _minimapView.OrderRequested -= IssueMinimapOrder;
        _minimapView.OrderRequested += IssueMinimapOrder;
    }

    private void IssueMinimapOrder(Vector3 worldPoint, bool attackMove, bool queued) =>
        _boundInput?.HandleMinimapOrder(worldPoint, attackMove, queued);
}
