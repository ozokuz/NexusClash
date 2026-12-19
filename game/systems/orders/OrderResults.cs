using System.Collections.Generic;
using Godot;

namespace NexusClash.Systems.Orders;

/// <summary>Outcome of issuing a move order to one or more Robots.</summary>
public readonly struct MoveOrderResult
{
    public readonly int AcceptedCount;
    public readonly int RejectedCount;
    public readonly string FailureReason;
    public readonly IReadOnlyList<Vector3> AssignedDestinations;

    public MoveOrderResult(int acceptedCount, int rejectedCount, string failureReason, IReadOnlyList<Vector3> assignedDestinations)
    {
        AcceptedCount = acceptedCount;
        RejectedCount = rejectedCount;
        FailureReason = failureReason;
        AssignedDestinations = assignedDestinations;
    }

    public bool AnyAccepted => AcceptedCount > 0;
    public bool AllAccepted => AcceptedCount > 0 && RejectedCount == 0;
}

/// <summary>Outcome of assigning Workers to a Resource Station.</summary>
public readonly struct AssignWorkerOrderResult
{
    public readonly int AcceptedCount;
    public readonly int RejectedCount;
    public readonly string FailureReason;

    public AssignWorkerOrderResult(int acceptedCount, int rejectedCount, string failureReason)
    {
        AcceptedCount = acceptedCount;
        RejectedCount = rejectedCount;
        FailureReason = failureReason;
    }

    public bool AnyAccepted => AcceptedCount > 0;
    public bool AllAccepted => AcceptedCount > 0 && RejectedCount == 0;
}

/// <summary>Outcome of ordering Workers to build a Construction site.</summary>
public readonly struct BuildOrderResult
{
    public readonly int AcceptedCount;
    public readonly int RejectedCount;
    public readonly string FailureReason;

    public BuildOrderResult(int acceptedCount, int rejectedCount, string failureReason)
    {
        AcceptedCount = acceptedCount;
        RejectedCount = rejectedCount;
        FailureReason = failureReason;
    }

    public bool AnyAccepted => AcceptedCount > 0;
    public bool AllAccepted => AcceptedCount > 0 && RejectedCount == 0;
}

/// <summary>Outcome of ordering Workers to deliver cargo to a Resource Station.</summary>
public readonly struct DeliverCargoOrderResult
{
    public readonly int AcceptedCount;
    public readonly int RejectedCount;
    public readonly string FailureReason;

    public DeliverCargoOrderResult(int acceptedCount, int rejectedCount, string failureReason)
    {
        AcceptedCount = acceptedCount;
        RejectedCount = rejectedCount;
        FailureReason = failureReason;
    }

    public bool AnyAccepted => AcceptedCount > 0;
    public bool AllAccepted => AcceptedCount > 0 && RejectedCount == 0;
}

/// <summary>Outcome of issuing an attack order to one or more Robots.</summary>
public readonly struct AttackOrderResult
{
    public readonly int AcceptedCount;
    public readonly int RejectedCount;
    public readonly string FailureReason;

    public AttackOrderResult(int acceptedCount, int rejectedCount, string failureReason)
    {
        AcceptedCount = acceptedCount;
        RejectedCount = rejectedCount;
        FailureReason = failureReason;
    }

    public bool AnyAccepted => AcceptedCount > 0;
    public bool AllAccepted => AcceptedCount > 0 && RejectedCount == 0;
}

/// <summary>Outcome of ordering Combat robots to rearm at a Munitions Factory.</summary>
public readonly struct RearmOrderResult
{
    public readonly int AcceptedCount;
    public readonly int RejectedCount;
    public readonly string FailureReason;

    public RearmOrderResult(int acceptedCount, int rejectedCount, string failureReason)
    {
        AcceptedCount = acceptedCount;
        RejectedCount = rejectedCount;
        FailureReason = failureReason;
    }

    public bool AnyAccepted => AcceptedCount > 0;
    public bool AllAccepted => AcceptedCount > 0 && RejectedCount == 0;
}
