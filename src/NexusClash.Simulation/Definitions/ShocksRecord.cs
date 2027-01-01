using System.Collections.Generic;
using System.Linq;

namespace NexusClash.Simulation.Definitions;

/// <summary>A card a shock plays when it hits: once on each of <paramref name="Goods"/>, or on the world when it names none.</summary>
public sealed record ShockCardRecord(CardRecord Card, ValueList<DefinitionId> Goods);

/// <summary>
/// A shock of an <see cref="EnvironmentRecord"/>: what goes wrong for everybody on the Market at once. How strong it is, is drawn when the match thinks of it and kept from everybody who doesn't pay until it hits.
/// </summary>
public sealed record ShockRecord
{
    public required DefinitionId Id { get; init; }

    /// <summary>What it does when it is mild.</summary>
    public ValueList<ShockCardRecord> Mild { get; init; } = [];

    /// <summary>What it does when it is hard.</summary>
    public ValueList<ShockCardRecord> Hard { get; init; } = [];

    public ValueList<ShockCardRecord> CardsOf(bool isHard) => isHard ? Hard : Mild;

    /// <summary>Every card of both strengths.</summary>
    public IEnumerable<ShockCardRecord> AllCards()
    {
        foreach (ShockCardRecord card in Mild)
        {
            yield return card;
        }

        foreach (ShockCardRecord card in Hard)
        {
            yield return card;
        }
    }

    /// <summary>
    /// True when a source of <paramref name="good"/> works slower in it, mild or hard. It doesn't say in which of the two, as nothing that asks may tell a player.
    /// </summary>
    public bool MaySlow(DefinitionId good)
    {
        foreach (ShockCardRecord card in AllCards())
        {
            if (card.Card.EffectOf<SlowSources>()?.Goods.Contains(good) == true)
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>True when everything that makes something burns more in it, mild or hard.</summary>
    public bool MayBurnMore => AllCards().Any(card => card.Card.EffectOf<BurnMore>() != null);

    /// <summary>Every Good it names, in either strength.</summary>
    public IEnumerable<DefinitionId> GoodsNamed()
    {
        foreach (ShockCardRecord card in AllCards())
        {
            foreach (DefinitionId good in card.Goods)
            {
                yield return good;
            }

            foreach (DefinitionId good in card.Card.EffectOf<SlowSources>()?.Goods ?? [])
            {
                yield return good;
            }

            if (card.Card.EffectOf<BurnMore>() is BurnMore more)
            {
                yield return more.Good;
            }
        }
    }
}

/// <summary>The rules an economy has for the shocks of its world (<see cref="EnvironmentRecord.Shocks"/>).</summary>
public sealed record ShocksRecord
{
    /// <summary>When shocks hit, how long before that everybody gets the forecast, and how long they last.</summary>
    public required EventTimesRecord Times { get; init; }

    /// <summary>How many of a thousand shocks are hard; the others are mild.</summary>
    public int HardPerMille { get; init; }

    /// <summary>What a Side pays to read in the forecast how strong the shock will be.</summary>
    public int ReadCredits { get; init; }

    /// <summary>How long before the Closing Bell the last shock and its aftermath are over at the latest, in seconds, so that no price it moved decides who wins.</summary>
    public int ClearBeforeBellSeconds { get; init; }

    /// <summary>What covering a building does: a card on it that lasts until the shock is over.</summary>
    public required CardRecord Cover { get; init; }

    /// <summary>What covering a building costs: one of these, as its owner likes.</summary>
    public ValueList<GoodAmount> CoverPrices { get; init; } = [];
}
