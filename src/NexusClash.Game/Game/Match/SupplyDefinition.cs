using Godot;
using NexusClash.Data;
using NexusClash.Simulation.Definitions;

namespace NexusClash.Match;

/// <summary>Editor-authored Packs, mending and Depots at the front of a Match mode with trays. <see cref="SupplyRecord"/> has the rules in full.</summary>
[GlobalClass]
public sealed partial class SupplyDefinition : Resource
{
    /// <summary>How many meals a full Pack holds, the one its fighter lives on counted with them.</summary>
    [Export] public int Meals { get; set; }

    /// <summary>How long a meal lasts.</summary>
    [Export] public float MealSeconds { get; set; }

    /// <summary>What the attack speed of a hungry fighter is multiplied by.</summary>
    [Export] public float HungryAttackSpeed { get; set; } = 1f;

    /// <summary>What a shooter with an empty Magazine does by hand, as a share of its shots.</summary>
    [Export] public float StickDamage { get; set; }

    /// <summary>How far it reaches by hand, in metres.</summary>
    [Export] public float StickRange { get; set; }

    /// <summary>How near the edge of a building a fighter fills its Pack, in metres.</summary>
    [Export] public float FillReach { get; set; }

    /// <summary>How near a building an Idle fighter goes there before it has run out, in metres.</summary>
    [Export] public float NearReach { get; set; }

    /// <summary>How often an Idle fighter looks after its Pack.</summary>
    [Export] public float LookSeconds { get; set; }

    /// <summary>How long it waits after it found nothing.</summary>
    [Export] public float WaitSeconds { get; set; }

    /// <summary>The ids of what buildings mend with, those they use first in front.</summary>
    [Export] public string[] MendGoods { get; set; } = [];

    /// <summary>How many HP one of those is worth.</summary>
    [Export] public int HpPerGood { get; set; }

    /// <summary>How many of each a damaged building asks its haulers for.</summary>
    [Export] public int MendTray { get; set; }

    /// <summary>What share of a Depot at the front is filled with what weapons fire.</summary>
    [Export] public float FrontShots { get; set; }

    /// <summary>What share is filled with food.</summary>
    [Export] public float FrontFood { get; set; }

    /// <summary>How far away, in metres, the HQ or Depot may stand from which the haulers of a Depot at the front fetch that.</summary>
    [Export] public float FrontReach { get; set; }

    public SupplyRecord ToRecord() => new()
    {
        Meals = Meals,
        MealSeconds = MealSeconds,
        HungryAttackSpeed = HungryAttackSpeed,
        StickDamage = StickDamage,
        StickRange = StickRange,
        FillReach = FillReach,
        NearReach = NearReach,
        LookSeconds = LookSeconds,
        WaitSeconds = WaitSeconds,
        MendGoods = AuthoredIds.ToIds(MendGoods),
        HpPerGood = HpPerGood,
        MendTray = MendTray,
        FrontShots = FrontShots,
        FrontFood = FrontFood,
        FrontReach = FrontReach,
    };
}
