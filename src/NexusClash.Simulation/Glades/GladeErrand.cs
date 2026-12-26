using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Matches;

namespace NexusClash.Simulation.Glades;

/// <summary>What a Worker does at the edge of a Glade.</summary>
internal enum GladeErrandKind
{
    /// <summary>It fetches what the lane costs, then works at it.</summary>
    Open = 0,

    /// <summary>It listens for the second sign.</summary>
    Listen = 1,

    /// <summary>It fetches what names the inside exactly, and uses it there.</summary>
    Name = 2,

    /// <summary>A fighter that stands in the Glade for an answer by force; the lane is the number of the Choice.</summary>
    Force = 3,

    /// <summary>A Worker that something in the Glade called. It stands there until it is let go or ordered away.</summary>
    Called = 4,

    /// <summary>It shuts the gate.</summary>
    Shut = 5,
}

/// <summary>
/// A Worker that is sent to <paramref name="Glade"/>. It ends with the Order. What it carries for the lane, <paramref name="Load"/> of a Good, isn't lost then.
/// </summary>
/// <param name="Lane">The number of its lane in <see cref="GladeState.Lanes"/>; for one that shuts the gate 1 from inside, else 0.</param>
/// <param name="Work">For how many ticks it has listened.</param>
internal readonly record struct GladeErrand(EntityId Unit, SideId Side, EntityId Glade, GladeErrandKind Kind, int Lane, int Load, int Work)
{
    public static GladeErrand Walk(IStateWalker walker, GladeErrand errand)
    {
        int unit = errand.Unit.Value;
        int side = (int)errand.Side;
        int glade = errand.Glade.Value;
        int kind = (int)errand.Kind;
        int lane = errand.Lane;
        int load = errand.Load;
        int work = errand.Work;
        walker.Walk(ref unit);
        walker.Walk(ref side);
        walker.Walk(ref glade);
        walker.Walk(ref kind);
        walker.Walk(ref lane);
        walker.Walk(ref load);
        walker.Walk(ref work);
        return new GladeErrand(new EntityId(unit), (SideId)side, new EntityId(glade), (GladeErrandKind)kind, lane, load, work);
    }
}

/// <summary>
/// The Survey party of one Side: a Worker with a cart that holds <paramref name="Load"/> of <paramref name="Good"/>. It waits for the call, goes to the Glade, and waits there for its turn.
/// </summary>
/// <param name="ArrivedAt">When it got there; <see cref="UnderWay"/> before.</param>
/// <param name="TurnEndsAt">Until when it can choose; 0 while it isn't its turn.</param>
internal readonly record struct SurveyParty(EntityId Unit, SideId Side, EntityId Glade, DefinitionId Good, int Load, long ArrivedAt, long TurnEndsAt, int PerMille)
{
    public const long UnderWay = long.MaxValue;
    public const int UsualPace = 1000;

    public bool HasArrived => ArrivedAt != UnderWay;

    public static SurveyParty Walk(IStateWalker walker, SurveyParty party)
    {
        int unit = party.Unit.Value;
        int side = (int)party.Side;
        int glade = party.Glade.Value;
        DefinitionId good = party.Good;
        int load = party.Load;
        long arrivedAt = party.ArrivedAt;
        long turnEndsAt = party.TurnEndsAt;
        int perMille = party.PerMille;
        walker.Walk(ref unit);
        walker.Walk(ref side);
        walker.Walk(ref glade);
        walker.Walk(ref good);
        walker.Walk(ref load);
        walker.Walk(ref arrivedAt);
        walker.Walk(ref turnEndsAt);
        walker.Walk(ref perMille);
        return new SurveyParty(new EntityId(unit), (SideId)side, new EntityId(glade), good, load, arrivedAt, turnEndsAt, perMille);
    }
}
