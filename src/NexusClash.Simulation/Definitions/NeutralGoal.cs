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

    /// <summary>True for a route that starts again after its last point.</summary>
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
        };
    }

    private static ValueList<Vector3> PostOf(Vector3? post) => post is Vector3 at ? [at] : [];
}
