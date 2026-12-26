using NexusClash.Simulation.Goods;

namespace NexusClash.Simulation.Definitions;

/// <summary>
/// A Unit's gameplay values: build cost and time, HP, size, movement and sight, and what it can do.
/// Each ability is independent: a Unit may have any mix of them, or none.
/// </summary>
public sealed record UnitRecord
{
    public required DefinitionId Id { get; init; }
    public GoodAmounts BuildCost { get; init; } = [];
    public float BuildSeconds { get; init; }
    public int MaxHp { get; init; }
    public float Speed { get; init; }
    public float SightRange { get; init; }

    /// <summary>The Unit cap it takes, in half places: 2 for a whole one, 1 for a Unit that shares a place with another its size.</summary>
    public int HalfPlaces { get; init; } = WholePlace;

    /// <summary>The <see cref="HalfPlaces"/> of a Unit that takes one whole place of the Unit cap.</summary>
    public const int WholePlace = 2;

    /// <summary>How it gathers Raw resources and delivers them; null when it can't.</summary>
    public GatheringRecord? Gathering { get; init; }

    /// <summary>How it steals from enemy buildings; null when it can't.</summary>
    public StealingRecord? Stealing { get; init; }

    /// <summary>True when it can work on Construction sites.</summary>
    public bool CanBuild { get; init; }

    /// <summary>True when it can be sent to race for something, such as with a bill to a Trader: any Unit that builds, and a Hero where the Match mode says for how many it counts.</summary>
    public bool CanRace => Hero != null || CanBuild;

    /// <summary>Its weapon; null when it can't attack.</summary>
    public WeaponRecord? Weapon { get; init; }

    /// <summary>What it carries to eat, which <see cref="MatchDefinitions.PlayedIn"/> gives every fighter in a Match mode with supply; null otherwise.</summary>
    public PackRecord? Pack { get; init; }

    /// <summary>What it does for the Units near it; null when nothing.</summary>
    public AuraRecord? Aura { get; init; }

    /// <summary>Its battery, in a Match mode that has them; null for one that never gets tired.</summary>
    public BatteryRecord? Battery { get; init; }

    /// <summary>How it fights better near its Side's buildings; null when it doesn't.</summary>
    public HomeGroundRecord? HomeGround { get; init; }

    /// <summary>True when fighting is its main job: its weapon picks targets by itself, or it strengthens those who fight. A Hero is no Combat unit.</summary>
    public bool IsCombatUnit => Hero == null && (Aura != null || Weapon is { PicksTargets: true });

    /// <summary>True when all it does is harm other Sides: a Combat unit, or one that steals and has no other work. A Match mode without combat has none.</summary>
    public bool IsOnlyForHarm => IsCombatUnit || (Hero == null && Stealing != null && !CanBuild);

    /// <summary>Its abilities as a Hero; null for any other Unit.</summary>
    public HeroRecord? Hero { get; init; }

    /// <summary>Chance, from 0 to 1, that its shield blocks a shot completely, from any direction; 0 without a shield. Melee strikes always land.</summary>
    public float ShieldBlockChance { get; init; }

    /// <summary>How close to an edge it must stand to gather, unload, build or Rearm, in metres.</summary>
    public float InteractionReach { get; init; }

    /// <summary>Its radius for avoidance, picking and reach, in metres.</summary>
    public float Radius { get; init; } = 0.25f;

    /// <summary>Its height, which sets how far destinations are sampled onto the navmesh, in metres.</summary>
    public float Height { get; init; } = 1.4f;
}
