using System.Collections.Generic;
using NexusClash.Entities.Units;
using NexusClash.Match;
using NexusClash.Simulation;
using NexusClash.Simulation.Matches;

namespace NexusClash.Systems.Orders;

/// <summary>The Order to carry Goods from one building to another.</summary>
public static partial class UnitCommandService
{
    /// <summary>Has <paramref name="units"/> carry Goods to <paramref name="to"/>, from <paramref name="from"/> or, without one, from wherever they lie nearest.</summary>
    public static QueueOrderResult IssueCarryOrder(IReadOnlyList<Unit> units, EntityId to, EntityId from, bool queued = false, MatchController? match = null)
    {
        OrderSummary summary = Submit(units, match, null, list => MatchOrders.Carry(list, to, from, queued), queued);
        return new QueueOrderResult(summary.Accepted, summary.Refused, summary.Reason);
    }
}
