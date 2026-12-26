using NexusClash.Simulation.Goods;

namespace NexusClash.Simulation.Matches;

/// <summary>Common Stores (<see cref="Definitions.SharingRecord"/>): when the buildings around one share with it (<see cref="LocalStores.Share"/>).</summary>
public sealed partial class Match
{
    /// <summary>Often enough that no batch waits for it: a tray holds more than a batch.</summary>
    private const int ShareEveryTicks = 5;

    private void TickCommonStores(SideId side)
    {
        if (_stores is not LocalStores stores || !HasKnowHow)
        {
            return;
        }

        foreach (LocalStores.Circle circle in stores.Circles)
        {
            if (circle.Depot.Side == side && circle.Depot.Sharing != null && (_tick + circle.Depot.Building.Value) % ShareEveryTicks == 0 && IsOpenForGoods(circle.Depot.Building))
            {
                stores.Share(circle, RushedOf(side)?.Id ?? stores.FirstCallOf(side), IsOpenForGoods);
            }
        }
    }
}
