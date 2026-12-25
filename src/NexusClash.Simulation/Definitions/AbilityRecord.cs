namespace NexusClash.Simulation.Definitions;

/// <summary>How a Hero's ability is used (ADR 0020).</summary>
public enum AbilityKind
{
    /// <summary>Always on, without an Order.</summary>
    Passive = 0,

    /// <summary>Triggered once by an Order, then unavailable until its cooldown finishes.</summary>
    Castable = 1,

    /// <summary>Turned on and off by an Order; its cooldown starts when it is turned off.</summary>
    Active = 2,
}

/// <summary>What an Order that casts an ability names.</summary>
public enum AbilityTargeting
{
    /// <summary>Nothing: it works on or around the Hero.</summary>
    Self = 0,

    /// <summary>A point on the ground.</summary>
    Point = 1,

    /// <summary>A building of the Hero's Team.</summary>
    Building = 2,

    /// <summary>A point the Hero casts towards, however far away it is.</summary>
    Direction = 3,
}

/// <summary>One of a Hero's five abilities, in the order the UI shows them (ADR 0020). Orders name them by number: append only.</summary>
public enum AbilitySlot
{
    CombatPassive = 0,
    FirstCombat = 1,
    SecondCombat = 2,
    SupportPassive = 3,
    Support = 4,
}

/// <summary>
/// One ability of a Hero: how it is used and, in <see cref="Effect"/>, what it does with which
/// numbers. Its id is unique in the match, so effects under way name the ability they come from.
/// </summary>
public sealed record AbilityRecord
{
    public required DefinitionId Id { get; init; }
    public AbilityKind Kind { get; init; }
    public AbilityTargeting Targeting { get; init; }
    public float CooldownSeconds { get; init; }

    /// <summary>How far from the Hero its point or building may lie, in metres; unused for one without a target or cast in a direction.</summary>
    public float CastRange { get; init; }

    public required AbilityEffect Effect { get; init; }
}
