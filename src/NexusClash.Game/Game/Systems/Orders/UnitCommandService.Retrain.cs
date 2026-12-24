using System.Collections.Generic;
using NexusClash.Entities.Buildings;
using NexusClash.Entities.Units;
using NexusClash.Match;
using NexusClash.Simulation.Definitions;

namespace NexusClash.Systems.Orders;

/// <summary>Retrain: the Order that sends Units to a building to change job.</summary>
public static partial class UnitCommandService
{
    /// <summary>Orders <paramref name="units"/> to become a <paramref name="job"/> at <paramref name="building"/>, after their other Orders when <paramref name="queued"/>.</summary>
    public static QueueOrderResult IssueRetrainOrder(
        IReadOnlyList<Unit> units, Building building, DefinitionId job, bool queued = false, MatchController? match = null)
    {
        OrderSummary summary = Submit(units, match, building, list => MatchOrders.Retrain(list, building, job, queued), queued);
        return new QueueOrderResult(summary.Accepted, summary.Refused, summary.Reason);
    }
}
