using System.Collections.Generic;
using Godot;
using NexusClash.Entities.Units;
using NexusClash.Match;

namespace NexusClash.Systems.Orders;

/// <summary>The Auto-rearm toggle: an Order that turns Auto-rearm on or off for each selected Unit with a Magazine.</summary>
public static partial class UnitCommandService
{
    /// <summary>
    /// Turns Auto-rearm on or off for every Unit in <paramref name="units"/> with a Magazine; the others are refused.
    /// The units' current Orders and Order queues are left as they are.
    /// </summary>
    public static AutoRearmOrderResult IssueSetAutoRearmOrder(IReadOnlyList<Unit>? units, bool enabled, MatchController? match = null)
    {
        OrderSummary summary = Submit(units, match, null, list => MatchOrders.SetAutoRearm(list, enabled));
        return new AutoRearmOrderResult(summary.Accepted, summary.Refused, summary.Reason);
    }

    /// <summary>
    /// The setting a toggle gives <paramref name="units"/>: on unless every Combat unit among them
    /// already has it on, so a mixed selection turns on together.
    /// </summary>
    public static bool AutoRearmToggleTarget(IReadOnlyList<Unit> units)
    {
        foreach (Unit unit in units)
        {
            if (unit != null && GodotObject.IsInstanceValid(unit) && unit.HasMagazine && unit.ShownDetail is not { AutoRearm: true })
            {
                return true;
            }
        }

        return false;
    }
}
