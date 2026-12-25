using System.Collections.Generic;
using NexusClash.Entities.Buildings;
using NexusClash.Entities.Units;
using NexusClash.Match;
using NexusClash.Simulation.Orders;

namespace NexusClash.Systems.Orders;

/// <summary>The Order that sends Units to steal from an enemy building.</summary>
public static partial class UnitCommandService
{
    /// <summary>Orders <paramref name="units"/> to steal from <paramref name="building"/> until they get another Order.</summary>
    public static QueueOrderResult IssueStealOrder(IReadOnlyList<Unit> units, Building building, MatchController? match = null)
    {
        OrderSummary summary = Submit(units, match, building, list => MatchOrders.ForUnits(MatchOrderKind.Steal, list, building));
        return new QueueOrderResult(summary.Accepted, summary.Refused, summary.Reason);
    }
}
