namespace NexusClash.Simulation.Definitions;

/// <summary>
/// What an army lives on in a Match mode where Goods lie in stores: each fighter has a Pack with its Magazine and a few meals and fills it
/// at an Out-tray or a Depot of its Side, and buildings mend with Goods from their own trays. Who eats what is Faction data (<see cref="FactionRecord.Food"/>).
/// </summary>
public sealed record SupplyRecord
{
    /// <summary>How many meals a full Pack holds, the one its fighter lives on counted with them.</summary>
    public int Meals { get; init; }

    /// <summary>How long a meal lasts, in seconds.</summary>
    public float MealSeconds { get; init; }

    /// <summary>How fast a hungry fighter attacks, as a share of its own rate. It doesn't recover HP either.</summary>
    public float HungryAttackSpeed { get; init; }

    /// <summary>What a shooter with an empty Magazine does by hand, as a share of the damage of its shots.</summary>
    public float StickDamage { get; init; }

    /// <summary>How far it reaches by hand, in metres.</summary>
    public float StickRange { get; init; }

    /// <summary>How near the edge of a building a fighter must stand to fill its Pack there, in metres.</summary>
    public float FillReach { get; init; }

    /// <summary>How near a building with what it lacks an Idle fighter must stand to go there before it has run out, in metres.</summary>
    public float NearReach { get; init; }

    /// <summary>How often, in seconds, an Idle fighter looks after its Pack.</summary>
    public float LookSeconds { get; init; }

    /// <summary>How long, in seconds, it waits until it looks again when no building it can reach has what it needs.</summary>
    public float WaitSeconds { get; init; }

    /// <summary>What buildings mend with, those they use first in front.</summary>
    public ValueList<DefinitionId> MendGoods { get; init; } = [];

    /// <summary>How many HP one of those is worth.</summary>
    public int HpPerGood { get; init; }

    /// <summary>How many of each a damaged building asks its haulers for.</summary>
    public int MendTray { get; init; }

    /// <summary>What share of a Depot at the front its haulers fill with what its Side's weapons fire.</summary>
    public float FrontShots { get; init; }

    /// <summary>What share they fill with food. Everything else has to do with the rest.</summary>
    public float FrontFood { get; init; }

    /// <summary>How far away, in metres, the HQ or Depot may stand from which the haulers of a Depot at the front fetch that.</summary>
    public float FrontReach { get; init; }
}

/// <summary>What a Unit carries for itself: so many meals, each of which lasts so many ticks.</summary>
public sealed record PackRecord(int Meals, int MealTicks);

/// <summary>What a shooter does with an empty Magazine: strikes for <paramref name="Damage"/> what is within <paramref name="Range"/> metres.</summary>
public sealed record StickRecord(int Damage, float Range);
