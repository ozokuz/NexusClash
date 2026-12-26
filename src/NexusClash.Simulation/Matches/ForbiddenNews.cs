using System.Numerics;
using NexusClash.Simulation.Definitions;

namespace NexusClash.Simulation.Matches;

/// <summary>What everybody hears of a Forbidden Glade, or of a thing out of one. The numbers are part of the wire format.</summary>
public enum ForbiddenNewsKind
{
    /// <summary>The Side paid back what it took from the other.</summary>
    CasePaid = 0,

    /// <summary>The Side confessed the worst it did, to the other.</summary>
    Confessed = 1,

    /// <summary>The Side forbade all attacks for so many seconds.</summary>
    TruceCalled = 2,

    /// <summary>So many of the Side's crews grew old where time runs faster, and left.</summary>
    CrewRetired = 3,

    /// <summary>The Side ended the danger of another Glade, whose contents are the thing.</summary>
    DangerEnded = 4,

    /// <summary>The Side stopped everything round the place for so many seconds, with the Relic that is the thing.</summary>
    TimeStopped = 5,

    /// <summary>The Side froze the price of the Good for so many seconds.</summary>
    PriceFrozen = 6,
}

/// <summary>Something of a Forbidden Glade that everybody hears of, wherever they are.</summary>
/// <param name="Other">The Side it was about beside <paramref name="Side"/>; Neutral for none.</param>
/// <param name="Thing">The Good, building or Unit it was about, as its kind says; null for none.</param>
public sealed record ForbiddenNews(long Tick, SideId Side, Vector3 Position, ForbiddenNewsKind Kind, SideId Other, DefinitionId? Thing, int Amount)
    : TickEvent(Tick, Side, Position);
