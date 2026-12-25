using System.Numerics;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Goods;
using NexusClash.Simulation.Heroes;
using NexusClash.Simulation.Matches;

namespace NexusClash.Simulation.Views;

/// <summary>What Heroes' abilities do to a Unit now, for everyone who sees it.</summary>
[System.Flags]
public enum UnitConditionFlags : byte
{
    None = 0,

    /// <summary>It moves and fires faster.</summary>
    Overclocked = 1,

    /// <summary>It moves and fires slower after having been faster.</summary>
    Tired = 2,

    /// <summary>It blocks every shot and walks slowly.</summary>
    Blocking = 4,

    /// <summary>It has another job for a while.</summary>
    Mustered = 8,

    /// <summary>A Hero that stands as a wall.</summary>
    Wall = 16,

    /// <summary>A Hero drags it.</summary>
    Pulled = 32,
}

/// <summary>What Heroes' abilities do to a building now, for everyone who sees it.</summary>
[System.Flags]
public enum BuildingConditionFlags : byte
{
    None = 0,

    /// <summary>It works faster.</summary>
    Bursting = 1,

    /// <summary>It rests after having worked faster.</summary>
    Resting = 2,

    /// <summary>It loses no HP and does no work.</summary>
    Braced = 4,

    /// <summary>Its player has its Crank on.</summary>
    Cranked = 8,
}

/// <summary>A Side's Hero as the Side itself (or a spectator) knows it.</summary>
/// <param name="Unit">The live Hero; none while it is dead or the Side never had one.</param>
/// <param name="Definition">What it is; null without one.</param>
/// <param name="Inside">The building it is inside; none while it stands on the ground.</param>
/// <param name="RespawnSeconds">Seconds until a finished Hero building brings one for free.</param>
public sealed record SideHeroView(EntityId Unit, DefinitionId? Definition, EntityId Inside, float RespawnSeconds)
{
    public bool IsAlive => !Unit.IsNone;
}

/// <summary>The Hero part of a Unit: the seconds until each of its abilities can be used again, in the order of <see cref="AbilitySlot"/>.</summary>
public sealed record HeroUnitView(ValueList<float> Cooldowns)
{
    public float CooldownOf(AbilitySlot slot) => (int)slot >= 0 && (int)slot < Cooldowns.Count ? Cooldowns[(int)slot] : 0f;
}

/// <summary>
/// What a Hero building's Team knows of its Side's Hero: whether it lives, the seconds until it
/// comes for free, and what reviving it now costs (null to an ally: a Side's Goods are its own).
/// </summary>
public sealed record HeroHomeView(bool IsHeroAlive, float RespawnSeconds, GoodAmounts? ReviveCost);

/// <summary>A storm or a portal's mouth on the ground (<see cref="AbilityArea"/>) the viewer's Team made or sees.</summary>
public sealed record AbilityAreaView(EntityId Id, SideId Side, DefinitionId Ability, Vector3 Position, float SecondsLeft);
