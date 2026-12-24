using NexusClash.Match;
using NexusClash.Simulation.Views;

namespace NexusClash.Entities.Units;

public sealed partial class Unit
{
    /// <summary>
    /// True when this Unit is Idle, as the match view says: no Order, an empty Order queue, and not
    /// fighting, gathering, building, rearming or recovering health at an HQ. A Unit of another
    /// Team, or one the view does not hold, is never Idle to the local player.
    /// </summary>
    public bool IsIdle(MatchController? match = null)
    {
        if (!IsAlive || Id.IsNone)
        {
            return false;
        }

        MatchView? view = (match ?? MatchController.FindFor(this))?.LastView;
        return view != null && view.TryGetUnit(Id, out UnitView shown) && shown.Detail is { IsIdle: true };
    }
}
