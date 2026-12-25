using NexusClash.Simulation.Goods;

namespace NexusClash.Simulation.Definitions;

/// <summary>What makes a Unit a Hero: its five abilities, one for each <see cref="AbilitySlot"/> in order (ADR 0020). A Side has one Hero at a time.</summary>
public sealed record HeroRecord(ValueList<AbilityRecord> Abilities)
{
    /// <summary>The ability in <paramref name="slot"/>; null for a number that is no slot.</summary>
    public AbilityRecord? AbilityIn(AbilitySlot slot) => (int)slot >= 0 && (int)slot < Abilities.Count ? Abilities[(int)slot] : null;

    /// <summary>The effect of its first ability with a <typeparamref name="T"/>; null when none has one.</summary>
    public T? EffectOf<T>()
        where T : AbilityEffect
    {
        foreach (AbilityRecord ability in Abilities)
        {
            if (ability.Effect is T effect)
            {
                return effect;
            }
        }

        return null;
    }

    /// <summary>The slot of its first ability with a <typeparamref name="T"/>; null when none has one.</summary>
    public AbilitySlot? SlotOf<T>()
        where T : AbilityEffect
    {
        for (int i = 0; i < Abilities.Count; i++)
        {
            if (Abilities[i].Effect is T)
            {
                return (AbilitySlot)i;
            }
        }

        return null;
    }
}

/// <summary>What makes a building a Hero building: the Hero it spawns, revives and heals inside, and what reviving costs with the whole respawn time left.</summary>
public sealed record HeroHomeRecord(DefinitionId Hero, GoodAmounts ReviveCost);
