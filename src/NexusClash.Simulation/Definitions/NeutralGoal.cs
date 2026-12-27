using System;
using System.Numerics;
using NexusClash.Simulation.Matches;

namespace NexusClash.Simulation.Definitions;

/// <summary>What a neutral Unit does with itself. The numeric values travel over LAN, so they must not change.</summary>
public enum NeutralGoalKind
{
    /// <summary>Stands at its post, whatever happens to it.</summary>
    Stand = 0,

    /// <summary>Walks a route from point to point, passing over a point it can't get to.</summary>
    WalkRoute = 1,

    /// <summary>Walks to random spots near its post, with a pause at each.</summary>
    Wander = 2,

    /// <summary>Attacks Units that come near its post, or that attack it, but doesn't follow them far.</summary>
    Guard = 3,

    /// <summary>Runs from Units that come near it, or that attack it.</summary>
    Flee = 4,

    /// <summary>Carries Goods to a point and puts them down there as a Pile; when it dies on the way, they lie where it fell.</summary>
    Carry = 5,

    /// <summary>Stands at its post until something attacks it, and goes for that.</summary>
    Retaliate = 6,

    /// <summary>Waits where it is and sets off just in time to be at its post when it is due (Match.Goals.Return.cs).</summary>
    Return = 7,

    /// <summary>Goes after what was taken from it, strikes whoever has it, and takes it back (Match.Goals.Follow.cs).</summary>
    Follow = 8,

    /// <summary>Goes to a place and stays for a while, and buildings near it stand still meanwhile (Match.Goals.Visit.cs).</summary>
    Visit = 9,

    /// <summary>Guards its post as <see cref="Guard"/> does, but lets one Team be.</summary>
    GuardFor = 10,
}

/// <summary>
/// The one goal a neutral Unit follows, given by whoever spawns it. Each kind is made by the method of its name,
/// which asks for what that kind needs. Without a point of its own the post is where the Unit was spawned.
/// </summary>
public sealed record NeutralGoal
{
    private NeutralGoal(NeutralGoalKind kind)
    {
        Kind = kind;
    }

    public NeutralGoalKind Kind { get; }

    /// <summary>The points of a route in order, or the post or destination alone; empty when the post is where it was spawned.</summary>
    public ValueList<Vector3> Points { get; private init; } = [];

    /// <summary>True for a route that starts again after its last point, and for a visitor that stays on the Map.</summary>
    public bool Loops { get; private init; }

    /// <summary>How far from its post it wanders or guards, or how near a Unit may come before it flees, in metres.</summary>
    public float Radius { get; private init; }

    /// <summary>How far from its post it follows one it fights, or how far it runs at a time, in metres.</summary>
    public float Reach { get; private init; }

    /// <summary>How long it stands at each spot it wanders to.</summary>
    public float PauseSeconds { get; private init; }

    /// <summary>What it carries; null for the other kinds.</summary>
    public DefinitionId? Good { get; private init; }

    /// <summary>How much of it.</summary>
    public int Amount { get; private init; }

    /// <summary>How long the Goods it carried lie on the ground.</summary>
    public float PileSeconds { get; private init; }

    /// <summary>The tick it is due in, for one that comes back.</summary>
    public long DueAt { get; private init; }

    /// <summary>How long it stays on a visit, or strikes a building before it takes back what lies there.</summary>
    public int StaySeconds { get; private init; }

    /// <summary>The Side whose Team it lets be; neutral for nobody's.</summary>
    public SideId Spares { get; private init; } = SideId.Neutral;

    /// <summary>True when what it still has to do is written with it: the first kinds have none of that.</summary>
    private static bool HasMore(int kind) => kind >= (int)NeutralGoalKind.Return;

    public static NeutralGoal Return(Vector3 post, long dueAt) => new(NeutralGoalKind.Return) { Points = [post], DueAt = dueAt };

    public static NeutralGoal Follow(Vector3 post, int strikeSeconds) => new(NeutralGoalKind.Follow) { Points = [post], StaySeconds = strikeSeconds };

    /// <param name="radius">How far from it a building may be to stand still, in metres.</param>
    /// <param name="then">Where it goes afterwards.</param>
    /// <param name="comesBack">False when it is gone from the Map then.</param>
    public static NeutralGoal Visit(Vector3 place, float radius, int seconds, Vector3 then, bool comesBack) =>
        new(NeutralGoalKind.Visit) { Points = [place, then], Loops = comesBack, Radius = radius, StaySeconds = seconds };

    public static NeutralGoal GuardFor(SideId spares, float radius, float reach, Vector3 post) =>
        new(NeutralGoalKind.GuardFor) { Points = [post], Radius = radius, Reach = reach, Spares = spares };

    public static NeutralGoal Stand(Vector3? post = null) => new(NeutralGoalKind.Stand) { Points = PostOf(post) };

    public static NeutralGoal WalkRoute(ValueList<Vector3> points, bool loops)
    {
        ArgumentNullException.ThrowIfNull(points);
        return points.Count > 0
            ? new(NeutralGoalKind.WalkRoute) { Points = points, Loops = loops }
            : throw new ArgumentException("A route needs a point.", nameof(points));
    }

    public static NeutralGoal Wander(float radius, float pauseSeconds, Vector3? post = null) =>
        new(NeutralGoalKind.Wander) { Points = PostOf(post), Radius = radius, PauseSeconds = pauseSeconds };

    public static NeutralGoal Guard(float radius, float reach, Vector3? post = null) =>
        new(NeutralGoalKind.Guard) { Points = PostOf(post), Radius = radius, Reach = reach };

    public static NeutralGoal Flee(float radius, float reach) => new(NeutralGoalKind.Flee) { Radius = radius, Reach = reach };

    public static NeutralGoal Carry(DefinitionId good, int amount, Vector3 to, float pileSeconds) =>
        new(NeutralGoalKind.Carry) { Points = [to], Good = good, Amount = amount, PileSeconds = pileSeconds };

    public static NeutralGoal Retaliate(float reach, Vector3? post = null) =>
        new(NeutralGoalKind.Retaliate) { Points = PostOf(post), Reach = reach };

    /// <summary>Walks <paramref name="goal"/>; when restoring, returns the one read instead.</summary>
    internal static NeutralGoal Walk(IStateWalker walker, NeutralGoal goal)
    {
        int kind = (int)goal.Kind;
        bool loops = goal.Loops;
        float radius = goal.Radius;
        float reach = goal.Reach;
        float pause = goal.PauseSeconds;
        DefinitionId? good = goal.Good;
        int amount = goal.Amount;
        float pileSeconds = goal.PileSeconds;
        int count = goal.Points.Count;
        walker.Walk(ref kind);
        walker.Walk(ref loops);
        walker.Walk(ref radius);
        walker.Walk(ref reach);
        walker.Walk(ref pause);
        walker.Walk(ref good);
        walker.Walk(ref amount);
        walker.Walk(ref pileSeconds);
        walker.Walk(ref count);
        long dueAt = goal.DueAt;
        int stay = goal.StaySeconds;
        int spares = (int)goal.Spares;
        if (HasMore(kind))
        {
            walker.Walk(ref dueAt);
            walker.Walk(ref stay);
            walker.Walk(ref spares);
        }

        var points = new Vector3[count];
        for (int i = 0; i < count; i++)
        {
            points[i] = walker.IsReading ? default : goal.Points[i];
            walker.Walk(ref points[i]);
        }

        return !walker.IsReading ? goal : new((NeutralGoalKind)kind)
        {
            Points = [.. points],
            Loops = loops,
            Radius = radius,
            Reach = reach,
            PauseSeconds = pause,
            Good = good,
            Amount = amount,
            PileSeconds = pileSeconds,
            DueAt = dueAt,
            StaySeconds = stay,
            Spares = (SideId)spares,
        };
    }

    private static ValueList<Vector3> PostOf(Vector3? post) => post is Vector3 at ? [at] : [];
}
