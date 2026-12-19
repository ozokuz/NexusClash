using System.Collections.Generic;
using NexusClash.Match;
using NexusClash.Simulation;
using NexusClash.Simulation.Orders;
using NexusClash.Systems.Orders;

namespace NexusClash.Systems.Lan;

/// <summary>Executes a Guest's Auto-rearm toggle Order on the Host.</summary>
internal sealed partial class LanHostCommandExecutor
{
    public AutoRearmOrderResult ExecuteSetAutoRearm(
        MatchController match,
        SideId senderSide,
        IReadOnlyList<int> robotIds,
        bool enabled,
        bool sendFeedbackToGuest)
    {
        var order = MatchOrder.SetAutoRearm(senderSide, [.. robotIds ?? []], enabled);
        OrderOutcome outcome = SubmitAndReport(match, senderSide, order, null, LanFeedbackChannel.Notice, sendFeedbackToGuest, out string reason);
        return new AutoRearmOrderResult(outcome.Accepted, outcome.Refused, reason);
    }
}
