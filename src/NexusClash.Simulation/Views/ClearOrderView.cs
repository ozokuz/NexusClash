using NexusClash.Simulation.Matches;
using NexusClash.Simulation.Orders;

namespace NexusClash.Simulation.Views;

/// <summary>
/// Something that Units of the viewer's Team were told to clear, now or once their other Orders are done. It says where and not what stands there: that is for whoever draws it to find
/// among the Deposits the Team knows, so it tells nothing new.
/// </summary>
/// <param name="Target">One piece; none for an area.</param>
/// <param name="Area">The area, when there is no <paramref name="Target"/>.</param>
public sealed record ClearOrderView(EntityId Target, ClearArea Area)
{
    /// <summary>True for a piece of a fill that is meant.</summary>
    public bool IsFor(DepositView piece) => piece.Fill != null && (Target.IsNone ? Area.Contains(piece.Position) : piece.Id == Target);
}
