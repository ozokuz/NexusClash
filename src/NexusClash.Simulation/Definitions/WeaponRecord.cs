namespace NexusClash.Simulation.Definitions;

/// <summary>
/// A Robot's weapon. One with a <see cref="Magazine"/> shoots, using one of its Good a shot; one
/// without strikes in melee, for free.
/// </summary>
public sealed record WeaponRecord
{
    public int Damage { get; init; }

    /// <summary>Seconds between shots or strikes.</summary>
    public float Interval { get; init; }
    public float Range { get; init; }

    /// <summary>
    /// True when it picks targets by itself, while Idle and on an Attack-move; false when it only
    /// attacks what its player orders. Enemies fire by themselves only at Robots with such a weapon.
    /// </summary>
    public bool PicksTargets { get; init; }

    /// <summary>What it shoots with; null for a melee weapon.</summary>
    public MagazineRecord? Magazine { get; init; }
}

/// <summary>A weapon's Magazine: how many shots it holds and the Good each shot takes, which it is Rearmed with.</summary>
public sealed record MagazineRecord(int Capacity, DefinitionId Good);
