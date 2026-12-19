using System;
using System.Collections.Generic;
using NexusClash.Entities;
using NexusClash.Entities.Robots;
using NexusClash.Systems.Orders;

namespace NexusClash.Match;

/// <summary>
/// The Order queue's part in recording (ADR 0009): a queued order is recorded once, when given;
/// the Orders a Robot later takes off its own queue follow from the simulation and are not recorded.
/// </summary>
public sealed partial class MatchController
{
    private int _orderRecordingSuppressed;

    /// <summary>Runs <paramref name="apply"/>, which gives orders that follow from ones already recorded, without recording them.</summary>
    public void ApplyWithoutRecording(Action apply)
    {
        ArgumentNullException.ThrowIfNull(apply);
        _orderRecordingSuppressed++;
        try
        {
            apply();
        }
        finally
        {
            _orderRecordingSuppressed--;
        }
    }

    private void ApplyQueuedOrder(MatchOrder order, List<Robot> robots, SideEntity? target)
    {
        RobotCommandService.EnqueueOrder(
            robots, order.Kind, target, order.Point, this, order.Spacing, order.StoppingDistance);
    }
}
