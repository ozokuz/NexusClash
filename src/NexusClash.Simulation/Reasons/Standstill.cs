using System.Numerics;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Matches;
using NexusClash.Simulation.Orders;

namespace NexusClash.Simulation.Reasons;

/// <summary>
/// Why a building stands still: the first reason, what is behind it, and so on, down to something its player can do something about.
/// Every reason has this one form, so whoever sends or draws it needs no change for a new one (ADR 0025).
/// </summary>
/// <param name="Steps">The chain, at least one step; the first is about the building itself.</param>
/// <param name="Helps">One or two Orders that would help, the best first, as any player could give them; empty when none would, and for a building of an ally.</param>
public sealed record Standstill(ValueList<ReasonStep> Steps, StandstillWeight Weight, ValueList<MatchOrder> Helps)
{
    /// <summary>What the chain comes down to. Buildings that stand still for one cause end with an equal step.</summary>
    public ReasonStep Cause => Steps[^1];
}

/// <summary>One step of the chain.</summary>
/// <param name="At">The building or Deposit it is about, where the camera jumps to; none for a <see cref="Place"/> or for nothing on the Map.</param>
public sealed record ReasonStep(ReasonKind Kind, EntityId At)
{
    /// <summary>A second building it names.</summary>
    public EntityId Other { get; init; }

    public DefinitionId? Good { get; init; }

    /// <summary>A number the kind explains.</summary>
    public int Amount { get; init; }

    public int OutOf { get; init; }

    /// <summary>Where the camera jumps to for what is no building or Deposit, such as a crossing of roads.</summary>
    public Vector3? Place { get; init; }
}

/// <summary>How much a standstill needs the player. Sent over LAN.</summary>
public enum StandstillWeight
{
    /// <summary>It ends by itself in a moment, so no sign shows it.</summary>
    Passing = 0,

    /// <summary>The player wanted it, or work goes on elsewhere for it: a sign shows it, but it is no alarm.</summary>
    Mild = 1,

    /// <summary>It goes on until somebody does something.</summary>
    Stuck = 2,
}
