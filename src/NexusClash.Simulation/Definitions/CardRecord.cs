using NexusClash.Simulation.Goods;

namespace NexusClash.Simulation.Definitions;

/// <summary>What a card is played on. Resources hold the numbers: append only.</summary>
public enum CardTargetKind
{
    /// <summary>A finished building of a rival.</summary>
    RivalBuilding = 0,

    /// <summary>A finished building of the player's own.</summary>
    OwnBuilding = 1,

    /// <summary>A Good on the Market.</summary>
    Good = 2,

    /// <summary>A rival that nobody bought.</summary>
    RivalSide = 3,

    /// <summary>The player's own Side, with its Branches where the effect says so.</summary>
    OwnSide = 4,

    /// <summary>The whole world, and everybody in it alike.</summary>
    World = 5,

    /// <summary>Any Side that nobody bought, the player's own too.</summary>
    AnySide = 6,

    /// <summary>A stake or a Construction site of a rival.</summary>
    RivalPlace = 7,

    /// <summary>A place on the Map where Units can walk.</summary>
    Ground = 8,
}

/// <summary>
/// A card: a few <see cref="CardEffect"/>s that work on a target for a time. A Scheme, a Patent and a shock each are one with rules of their own around it, and what a
/// card does is only here. A new card is data wherever its effects exist; nothing compares its <see cref="Id"/>.
/// </summary>
public sealed record CardRecord
{
    public required DefinitionId Id { get; init; }

    public CardTargetKind Target { get; init; }

    public ValueList<CardEffect> Effects { get; init; } = [];

    /// <summary>How long after it was played it begins to work, in seconds. Meanwhile it shows at its target.</summary>
    public int NoticeSeconds { get; init; }

    /// <summary>How long it works, in seconds; 0 for until something ends it.</summary>
    public int Seconds { get; init; }

    /// <summary>How long its aftermath lasts once it no longer works, in seconds. Only the effects that say so have one.</summary>
    public int AfterSeconds { get; init; }

    /// <summary>Refuses a card that does nothing, has a time below 0 or an effect that can't work on its target. <paramref name="owner"/> names what it belongs to.</summary>
    internal void RequireSane(string owner)
    {
        if (Effects.Count == 0 || !System.Enum.IsDefined(Target) || NoticeSeconds < 0 || Seconds < 0 || AfterSeconds < 0)
        {
            throw new System.ArgumentException($"Card \"{Id}\" of {owner} does nothing or has a number that makes no sense.");
        }

        foreach (CardEffect effect in Effects)
        {
            effect.RequireSane($"Card \"{Id}\"", Target);
        }
    }

    /// <summary>What <paramref name="recipe"/> still needs of <paramref name="inputs"/> on a Side this card works for.</summary>
    public GoodAmounts InputsLeftOf(FactoryRecipeRecord recipe, GoodAmounts inputs)
    {
        foreach (CardEffect effect in Effects)
        {
            inputs = effect is WaiveInputs waived ? waived.LeftOf(recipe, inputs) : inputs;
        }

        return inputs;
    }

    /// <summary>What a batch of <paramref name="outputs"/> in <paramref name="building"/> is on a Side this card works for.</summary>
    public GoodAmounts OutputsWith(DefinitionId building, GoodAmounts outputs)
    {
        foreach (CardEffect effect in Effects)
        {
            outputs = effect is AddByProduct more ? more.AddTo(building, outputs) : outputs;
        }

        return outputs;
    }

    /// <summary>Its effect of type <typeparamref name="T"/>; null when it has none.</summary>
    public T? EffectOf<T>()
        where T : CardEffect
    {
        foreach (CardEffect effect in Effects)
        {
            if (effect is T found)
            {
                return found;
            }
        }

        return null;
    }
}
