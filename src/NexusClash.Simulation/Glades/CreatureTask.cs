using System.Numerics;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Matches;

namespace NexusClash.Simulation.Glades;

/// <summary>What a creature of a Glade is told to do. Resources hold the numbers: append only.</summary>
public enum CreatureTaskKind
{
    /// <summary>Stands where it is.</summary>
    Stay = 0,

    /// <summary>Comes from far away and is in the Glade when the clock runs out.</summary>
    ComeHome = 1,

    /// <summary>Attacks whoever comes near its Glade.</summary>
    Guard = 2,

    /// <summary>Stands until somebody attacks it.</summary>
    Retaliate = 3,

    /// <summary>Goes after what was taken out of its Glade.</summary>
    Follow = 4,

    /// <summary>Goes to a place, and the buildings near it stand still while it is there.</summary>
    Visit = 5,

    /// <summary>Walks off the Map.</summary>
    Leave = 6,

    /// <summary>Walks about in its Glade.</summary>
    Wander = 7,

    /// <summary>Is gone at once.</summary>
    LieDown = 8,
}

/// <summary>A place on the Map that follows from a Glade. Resources hold the numbers: append only.</summary>
public enum GladePoint
{
    /// <summary>The open space of the Glade.</summary>
    Inside = 0,

    /// <summary>The inner end of the lane that was cut last.</summary>
    Lane = 1,

    /// <summary>The edge of the Map, as far off as one can walk within the clock.</summary>
    MapEdge = 2,

    /// <summary>The building nearest the Glade of the Side it is about.</summary>
    Base = 3,

    /// <summary>The tallest building near the Glade, whoever's it is.</summary>
    TallBuilding = 4,

    /// <summary>The road near the Glade where most others meet.</summary>
    BusyRoad = 5,
}

/// <summary>Whom something is about that comes out of a Glade. It is one rule for all of them. Resources hold the numbers: append only.</summary>
public enum Whose
{
    /// <summary>Whoever gave the answer.</summary>
    Winner = 0,

    /// <summary>The Side with the building nearest the Glade: the clock doesn't care who opened it.</summary>
    Nearest = 1,

    /// <summary>Whoever opened it.</summary>
    Opener = 2,

    /// <summary>The nearest Side that isn't on the Team of who answered.</summary>
    WinnersRival = 3,

    /// <summary>The nearest Side that isn't on the Team of who opened it.</summary>
    OpenersRival = 4,

    /// <summary>Everybody.</summary>
    All = 5,
}

/// <summary>
/// The one thing a creature does, as data: its kind, where, and how far. The match makes a <see cref="NeutralGoal"/> of it, so a creature has no will of its own.
/// </summary>
public sealed record CreatureTask(CreatureTaskKind Kind)
{
    /// <summary>Where it goes, for a Visit.</summary>
    public GladePoint At { get; init; } = GladePoint.Inside;

    /// <summary>Whose place that is.</summary>
    public Whose Whose { get; init; } = Whose.Nearest;

    /// <summary>How near one may come before it attacks, how far it walks about, or how far round it buildings stand still, in metres.</summary>
    public float Radius { get; init; }

    /// <summary>How far from its post it follows whoever it fights, in metres.</summary>
    public float Reach { get; init; }

    /// <summary>How long it stays on a Visit, or strikes a building before it has back what lies there, in seconds.</summary>
    public int Seconds { get; init; }

    /// <summary>True when it goes back into its Glade after a Visit instead of off the Map.</summary>
    public bool ComesBack { get; init; }

    /// <summary>True for a guard that lets the Team of who answered be.</summary>
    public bool SparesWinner { get; init; }

    internal bool IsSane => System.Enum.IsDefined(Kind) && System.Enum.IsDefined(At) && System.Enum.IsDefined(Whose) && Radius >= 0f && Reach >= 0f && Seconds >= 0
        && (Kind != CreatureTaskKind.Visit || Seconds >= 1) && (Kind is not (CreatureTaskKind.Guard or CreatureTaskKind.Retaliate) || Reach > 0f);
}

/// <summary>A creature that belongs to <paramref name="Glade"/>. The last Side that hit it is who beat it.</summary>
internal readonly record struct GladeCreature(EntityId Unit, EntityId Glade, SideId LastHitBy)
{
    public static GladeCreature Walk(Matches.IStateWalker walker, GladeCreature creature)
    {
        int unit = creature.Unit.Value;
        int glade = creature.Glade.Value;
        int by = (int)creature.LastHitBy;
        walker.Walk(ref unit);
        walker.Walk(ref glade);
        walker.Walk(ref by);
        return new GladeCreature(new EntityId(unit), new EntityId(glade), (SideId)by);
    }
}
