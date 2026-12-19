namespace NexusClash.Simulation.Orders;

/// <summary>A number the issuer picks for an order; the order's <see cref="OrderOutcome"/> carries it back. Never stored in Replays.</summary>
public readonly record struct OrderTag(uint Value)
{
    public static readonly OrderTag None = new(0);
}
