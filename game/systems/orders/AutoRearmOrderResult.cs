namespace NexusClash.Systems.Orders;

/// <summary>Outcome of turning Auto-rearm on or off for one or more Robots.</summary>
public readonly struct AutoRearmOrderResult
{
    public readonly int AcceptedCount;
    public readonly int RejectedCount;
    public readonly string FailureReason;

    public AutoRearmOrderResult(int acceptedCount, int rejectedCount, string failureReason)
    {
        AcceptedCount = acceptedCount;
        RejectedCount = rejectedCount;
        FailureReason = failureReason;
    }

    public bool AnyAccepted => AcceptedCount > 0;
    public bool AllAccepted => AcceptedCount > 0 && RejectedCount == 0;
}
