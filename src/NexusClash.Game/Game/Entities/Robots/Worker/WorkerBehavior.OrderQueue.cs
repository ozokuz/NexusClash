namespace NexusClash.Entities.Robots.Worker;

/// <summary>What the Order queue needs to know about the Worker's current Order.</summary>
public sealed partial class WorkerBehavior
{
    /// <summary>True while the Worker works a Station (Assign to Station), an Order that never ends by itself.</summary>
    public bool IsOnLoopingOrder => (_assignedStation != null && !_oneTimeDelivery) || _stationAfterUnload != null;
}
