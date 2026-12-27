using System.Numerics;
using NexusClash.Simulation.Matches;

namespace NexusClash.Simulation.Glades;

/// <summary>How near to waking what sleeps in <paramref name="Glade"/> is: <paramref name="Unrest"/> thousandths at tick <paramref name="At"/>, and less with every quiet minute since.</summary>
internal readonly record struct Sleeper(EntityId Glade, int Unrest, long At)
{
    public static Sleeper Walk(IStateWalker walker, Sleeper sleeper)
    {
        (int glade, int unrest, long at) = (sleeper.Glade.Value, sleeper.Unrest, sleeper.At);
        walker.Walk(ref glade);
        walker.Walk(ref unrest);
        walker.Walk(ref at);
        return new Sleeper(new EntityId(glade), unrest, at);
    }
}

/// <summary>A giant that walks straight ahead until it is off the Map. It stands and stretches until tick <paramref name="SetsOffAt"/>.</summary>
/// <param name="Damage">What each second below its feet takes off.</param>
internal readonly record struct GiantWalk(Vector3 Position, Vector3 Way, long SetsOffAt, int Damage)
{
    public static GiantWalk Walk(IStateWalker walker, GiantWalk giant)
    {
        (Vector3 position, Vector3 way, long at, int damage) = (giant.Position, giant.Way, giant.SetsOffAt, giant.Damage);
        walker.Walk(ref position);
        walker.Walk(ref way);
        walker.Walk(ref at);
        walker.Walk(ref damage);
        return new GiantWalk(position, way, at, damage);
    }
}
