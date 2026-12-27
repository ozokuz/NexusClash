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

    /// <summary>The Side ended the danger of another Glade, whose contents are the thing for those who know them.</summary>
    DangerEnded = 4,

    /// <summary>The Side stopped everything round the place for so many seconds, with the Relic that is the thing.</summary>
    TimeStopped = 5,

    /// <summary>The Side froze the price of the Good for so many seconds.</summary>
    PriceFrozen = 6,

    /// <summary>The Cover of Glades is only so many cells thick because of the Side, or gone.</summary>
    CoversThinned = 7,

    /// <summary>A star drifts to the building that is the thing, of the Side.</summary>
    StarLoose = 8,

    /// <summary>The Side ended the Storm.</summary>
    StormEnded = 9,

    /// <summary>The Side had to buy the star from the other for so many Credits.</summary>
    StarPassed = 10,

    /// <summary>The Side had the star last and paid so many Credits for the damage.</summary>
    StarPaid = 11,

    /// <summary>The Side knows from now on where all Relics are.</summary>
    RelicsTold = 12,

    /// <summary>A giant is up because of the Side, and sets off in so many seconds.</summary>
    GiantAwake = 13,

    /// <summary>What turned Storms away stands no more, and all of them come down there.</summary>
    StormsCameBack = 14,

    /// <summary>The Empty Coat left a building of the other Side and works in one of the Side now.</summary>
    CoatMoved = 15,

    /// <summary>A Glade that the Side opened quietly woke up after all.</summary>
    GladeWoke = 16,

    /// <summary>The guardian that is the thing, which the Side keeps, has nothing to eat.</summary>
    GuardianHungry = 17,

    /// <summary>It went hungry for too long and is nobody's any more.</summary>
    GuardianTurned = 18,

    /// <summary>The Cover of a Glade that the Side opened stands again where it had cut a lane.</summary>
    CoverClosed = 19,
}

/// <summary>Something of a Forbidden Glade that everybody hears of, wherever they are. A Glade that wakes and a kept guardian are only for the Side's Team.</summary>
/// <param name="Other">The Side it was about beside <paramref name="Side"/>; Neutral for none.</param>
/// <param name="Thing">The Good, building or Unit it was about, as its kind says; null for none.</param>
public sealed record ForbiddenNews(long Tick, SideId Side, Vector3 Position, ForbiddenNewsKind Kind, SideId Other, DefinitionId? Thing, int Amount)
    : TickEvent(Tick, Side, Position);
