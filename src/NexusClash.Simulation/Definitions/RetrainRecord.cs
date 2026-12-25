using NexusClash.Simulation.Goods;

namespace NexusClash.Simulation.Definitions;

/// <summary>
/// One change of job a building offers (Retrain): a <see cref="From"/> inside it becomes a
/// <see cref="To"/>. A change back to <see cref="From"/>, when the same building offers it, refunds a
/// share of <see cref="Cost"/>, on top of its own <see cref="Refund"/>.
/// </summary>
public sealed record RetrainRecord
{
    public required DefinitionId From { get; init; }
    public required DefinitionId To { get; init; }

    /// <summary>The Goods the Unit's training takes when it starts.</summary>
    public GoodAmounts Cost { get; init; } = [];

    /// <summary>The Goods it gives back when it is done, for a Unit that was trained somewhere else.</summary>
    public GoodAmounts Refund { get; init; } = [];

    /// <summary>How long the training runs once it has started.</summary>
    public float Seconds { get; init; }
}
