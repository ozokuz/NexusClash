namespace NexusClash.Simulation.Matches;

/// <summary>
/// Names one entity of a <see cref="Match"/>. Ids increase through the match and are never reused,
/// so a reference to a removed entity stays distinguishable from a live one; zero means "none".
/// </summary>
public readonly record struct EntityId(int Value) : System.IComparable<EntityId>
{
    /// <summary>No entity.</summary>
    public static EntityId None => default;

    /// <summary>True for <see cref="None"/>.</summary>
    public bool IsNone => Value == 0;

    public int CompareTo(EntityId other) => Value.CompareTo(other.Value);

    public override string ToString() => IsNone ? "none" : Value.ToString(System.Globalization.CultureInfo.InvariantCulture);
}
