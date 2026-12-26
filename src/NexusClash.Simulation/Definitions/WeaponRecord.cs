namespace NexusClash.Simulation.Definitions;

/// <summary>
/// A Unit's weapon. One with a <see cref="Magazine"/> shoots, using one of its Good a shot; one
/// without strikes in melee, or shoots when it <see cref="FiresFreely"/>, for free.
/// </summary>
public sealed record WeaponRecord
{
    public int Damage { get; init; }

    /// <summary>Seconds between shots or strikes.</summary>
    public float Interval { get; init; }
    public float Range { get; init; }

    /// <summary>
    /// True when it picks targets by itself, while Idle and on an Attack-move; false when it only
    /// attacks what its player orders. Idle enemy Units fire only at Units with such a weapon.
    /// </summary>
    public bool PicksTargets { get; init; }

    /// <summary>How it goes for enemies past its range while it picks targets; null when it only fights those within it.</summary>
    public ChargeRecord? Charge { get; init; }

    /// <summary>What it shoots with; null for a melee weapon and one that fires freely.</summary>
    public MagazineRecord? Magazine { get; init; }

    /// <summary>What it does with an empty Magazine; null when it can't do anything then. Only a Match mode with supply gives one.</summary>
    public StickRecord? Stick { get; init; }

    /// <summary>True when it shoots without a Magazine, as a ranged Hero does.</summary>
    public bool FiresFreely { get; init; }

    /// <summary>How fast it attacks with no HP left, as a share of its speed unhurt; it rises evenly as the Unit's HP falls. 1 when wounds change nothing.</summary>
    public float WoundedAttackSpeed { get; init; } = 1f;

    /// <summary>How its shots burst where they land; null when a shot hurts only what it hits. Unused in melee.</summary>
    public BlastRecord? Blast { get; init; }

    /// <summary>How much each hit takes out of its target's Magazine; it is gone, not gained.</summary>
    public int MagazineDrain { get; init; }

    /// <summary>True when the Unit dies as its strike lands, whatever that did. It counts as lost, and nobody is credited with it. Melee only.</summary>
    public bool KillsUser { get; init; }
}

/// <summary>
/// A shot that bursts: it hurts every enemy whose edge is within <paramref name="Radius"/> metres of where it
/// lands. With a chance of <paramref name="ScatterChance"/> it lands off its mark, up to
/// <paramref name="ScatterDistance"/> metres away in any direction.
/// </summary>
public sealed record BlastRecord(float Radius, float ScatterChance = 0f, float ScatterDistance = 0f);

/// <summary>
/// How a weapon that picks targets charges: it goes for enemies within <paramref name="EngageRange"/>
/// metres, longer than the weapon's own range. While Idle it gives up once it is further than
/// <paramref name="Leash"/> metres from where it stood; an Attack-move has no leash.
/// </summary>
public sealed record ChargeRecord(float EngageRange, float Leash);

/// <summary>A weapon's Magazine: how many shots it holds and the Good each shot takes, which it is Rearmed with.</summary>
public sealed record MagazineRecord(int Capacity, DefinitionId Good);
