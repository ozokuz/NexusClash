using System;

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

    /// <summary>A Unit of the Hero's Team, the Hero itself included.</summary>
    FriendlyUnit = 4,

    /// <summary>An enemy Unit the Team sees now.</summary>
    EnemyUnit = 5,

    /// <summary>An enemy building the Team sees now; one it only remembers won't do.</summary>
    EnemyBuilding = 6,

    /// <summary>A Deposit the Team sees now.</summary>
    Deposit = 7,
}

/// <summary>Questions about an <see cref="AbilityTargeting"/>.</summary>
public static class AbilityTargetings
{
    /// <summary>True when the Order names a Unit, building or Deposit by its id, not a point or nothing.</summary>
    public static bool NamesTarget(this AbilityTargeting targeting) =>
        targeting is not (AbilityTargeting.Self or AbilityTargeting.Point or AbilityTargeting.Direction);
}

/// <summary>What an ability leaves out of the Units or buildings its <see cref="AbilityTargeting"/> takes.</summary>
[Flags]
public enum AbilityTargetLimits
{
    None = 0,

    /// <summary>Ordinary Units only.</summary>
    NoHeroes = 1,

    /// <summary>Not an ally's.</summary>
    OnlyOwnSide = 2,

    /// <summary>No HQ.</summary>
    NoHqs = 4,

    /// <summary>Construction sites only.</summary>
    OnlySites = 8,

    /// <summary>Finished or not, only what makes a Good.</summary>
    OnlyGoodsFactories = 16,

    /// <summary>No Construction sites.</summary>
    OnlyFinished = 32,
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
    public AbilityTargetLimits TargetLimits { get; init; }
    public float CooldownSeconds { get; init; }

    /// <summary>How far from the Hero its point, or the edge of its target, may lie, in metres; 0 for any distance. Unused for one without a target or cast in a direction.</summary>
    public float CastRange { get; init; }

    /// <summary>
    /// The choices one of which a cast must name, by its number from 1; empty for an ability without
    /// one. What each is worth to the effect: for a <see cref="PiercingLine"/>, the share of its most Goods it takes.
    /// A <see cref="ChangeOath"/> goes by the number alone.
    /// </summary>
    public ValueList<float> Choices { get; init; } = [];

    public required AbilityEffect Effect { get; init; }

    /// <summary>What it is instead in a Match mode without combat, with an id of its own; null when it is the same there, or nothing when it is for combat.</summary>
    public AbilityRecord? WithoutCombat { get; init; }

    /// <summary>True when it has no place in a Match mode without combat: it is one of the Hero's three combat abilities in <paramref name="slot"/>, is cast on an enemy or works with each hit.</summary>
    public bool IsForCombat(AbilitySlot slot) =>
        slot is AbilitySlot.CombatPassive or AbilitySlot.FirstCombat or AbilitySlot.SecondCombat
        || Targeting is AbilityTargeting.EnemyUnit or AbilityTargeting.EnemyBuilding
        || Effect is StealOnHit;
}
