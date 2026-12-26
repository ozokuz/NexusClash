using System.Collections.Generic;
using NexusClash.Entities.Buildings;
using NexusClash.Entities.Units;
using NexusClash.Match;
using NexusClash.Simulation;
using NexusClash.Simulation.Matches;
using NexusClash.Simulation.Orders;

namespace NexusClash.Systems.Orders;

/// <summary>Crew: the Order that sends Units into a building to work it, and the one that lets them out.</summary>
public static partial class UnitCommandService
{
    /// <summary>Orders <paramref name="units"/> to crew <paramref name="building"/>, after their other Orders when <paramref name="queued"/>.</summary>
    public static QueueOrderResult IssueCrewOrder(IReadOnlyList<Unit> units, Building building, bool queued = false, MatchController? match = null)
    {
        OrderSummary summary = Submit(units, match, building, list => MatchOrders.Crew(list, building, queued), queued);
        return new QueueOrderResult(summary.Accepted, summary.Refused, summary.Reason);
    }

    /// <summary>Sends <paramref name="units"/> into <paramref name="building"/> until the Storm is over.</summary>
    public static QueueOrderResult TakeShelter(IReadOnlyList<Unit> units, Building building, MatchController? match = null)
    {
        OrderSummary summary = Submit(units, match, building, list => MatchOrders.TakeShelter(list, building));
        return new QueueOrderResult(summary.Accepted, summary.Refused, summary.Reason);
    }

    /// <summary>Lets <paramref name="units"/> out of <paramref name="building"/>, or its whole crew when none are named, for <paramref name="side"/>.</summary>
    public static void ReleaseCrew(SideId side, Building building, IReadOnlyList<EntityId> units, MatchController match) =>
        match.Submit(
            MatchOrder.ReleaseCrew(side, building.Id, units),
            outcome => match.ReportRefusal(OrderRejectionText.Format(outcome, building)));
}
