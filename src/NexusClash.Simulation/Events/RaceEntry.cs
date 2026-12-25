using NexusClash.Simulation.Matches;

namespace NexusClash.Simulation.Events;

/// <summary>A Unit in a race to <paramref name="Place"/>: on its way there, or waiting its turn since tick <paramref name="ArrivedAt"/>. It ends with the Unit's Order.</summary>
public readonly record struct RaceEntry(EntityId Unit, EntityId Place, long ArrivedAt)
{
    /// <summary>The <see cref="ArrivedAt"/> of a Unit that is still on its way: later than any other.</summary>
    public const long UnderWay = long.MaxValue;

    public bool HasArrived => ArrivedAt != UnderWay;

    internal static RaceEntry Walk(IStateWalker walker, RaceEntry entry)
    {
        int unit = entry.Unit.Value;
        int place = entry.Place.Value;
        long arrivedAt = entry.ArrivedAt;
        walker.Walk(ref unit);
        walker.Walk(ref place);
        walker.Walk(ref arrivedAt);
        return new RaceEntry(new EntityId(unit), new EntityId(place), arrivedAt);
    }
}
