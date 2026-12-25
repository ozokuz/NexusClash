using System.Collections.Generic;
using NexusClash.Entities.Units;
using NexusClash.Match;
using NexusClash.Simulation.Matches;

namespace NexusClash.Systems.Orders;

/// <summary>The Order that sends Workers to carry off a Pile.</summary>
public static partial class UnitCommandService
{
    /// <summary>Orders <paramref name="units"/> to gather Pile <paramref name="pile"/>, after their other Orders when <paramref name="queued"/>.</summary>
    public static QueueOrderResult IssueGatherPileOrder(IReadOnlyList<Unit> units, EntityId pile, bool queued = false, MatchController? match = null)
    {
        OrderSummary summary = Submit(units, match, null, list => MatchOrders.GatherPile(list, pile, queued), queued);
        return new QueueOrderResult(summary.Accepted, summary.Refused, summary.Reason);
    }
}
