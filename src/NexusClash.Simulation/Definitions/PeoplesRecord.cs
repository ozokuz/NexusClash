using System;
using System.Collections.Generic;
using System.Linq;
using NexusClash.Simulation.Goods;
using NexusClash.Simulation.MapGeneration;
using NexusClash.Simulation.Peoples;

namespace NexusClash.Simulation.Definitions;

/// <summary>
/// The neutral peoples of a Match mode: small settlements that were there before anybody, each with a liking for every Side. A mode without them has none on its Maps, and holds and walks nothing of them.
/// </summary>
public sealed record PeoplesRecord
{
    /// <summary>The places a Map keeps free for settlements (<see cref="MapGenerationRules.Reserved"/>), one people to each.</summary>
    public required PlaceSetRules Places { get; init; }

    /// <summary>How many of them a match has at most. A Map with fewer places has fewer.</summary>
    public int Count { get; init; }

    /// <summary>The most a people can like a Side. The least is 0, and that is where all begin.</summary>
    public int MostLiking { get; init; }

    /// <summary>From which liking on the Side they like best flies their flag.</summary>
    public int FlagLiking { get; init; }

    /// <summary>The Renown a Side has for as long as it flies a flag.</summary>
    public int FlagRenown { get; init; }

    /// <summary>For how many Weather cycles a people that bears a grudge likes a Side not at all.</summary>
    public int GrudgeCycles { get; init; }

    /// <summary>The Renown it costs to attack a people, once in each cycle.</summary>
    public int AttackRenown { get; init; }

    /// <summary>How much less every people likes a Side whose fighters are the first to cross the border of another.</summary>
    public int BorderLiking { get; init; }

    /// <summary>How a match is won by Renown; null for one in which it is only fame.</summary>
    public RenownVictoryRecord? Victory { get; init; }

    /// <summary>How many of the last changes of a liking everybody can read, for each people and Side.</summary>
    public int NotesKept { get; init; }

    /// <summary>Every people there is, whatever world it needs.</summary>
    public ValueList<NeutralPeopleRecord> Catalogue { get; init; } = [];

    /// <summary>The people <paramref name="id"/>. Throws when the mode has none.</summary>
    public NeutralPeopleRecord Get(DefinitionId id) => Catalogue.FirstOrDefault(each => each.Id == id) ?? throw new ArgumentException($"The mode has no people \"{id}\".", nameof(id));

    /// <summary>True when <paramref name="building"/> is only there for a people (<see cref="PeopleWish.Buildings"/>), and none of <paramref name="living"/> is it: nobody can place it then.</summary>
    public bool IsForNobody(DefinitionId building, IEnumerable<DefinitionId> living)
    {
        bool isForPeople = false;
        foreach (NeutralPeopleRecord each in Catalogue)
        {
            if (each.Wishes.Any(wish => wish.Buildings.Contains(building)))
            {
                isForPeople = true;
                if (living.Contains(each.Id))
                {
                    return false;
                }
            }
        }

        return isForPeople;
    }

    internal bool IsSane => Places.IsSound && Count >= 1 && MostLiking >= 1 && FlagLiking >= 1 && FlagLiking <= MostLiking && FlagRenown >= 0 && GrudgeCycles >= 0 && AttackRenown >= 0 && BorderLiking >= 0 && NotesKept >= 1 && Victory is null or { Renown: > 0, Cycles: > 0 };
}

/// <summary>The victory by Renown.</summary>
/// <param name="Renown">How much of it a Side needs. It must be more than every rival has, too.</param>
/// <param name="Cycles">For how many whole Weather cycles it has to stay so.</param>
public sealed record RenownVictoryRecord(int Renown, int Cycles);

/// <summary>
/// A neutral people: where it lives, what it wants of a Side in each Weather cycle and what the Side with its flag gets. It is put together from parts, so a new one is data wherever its parts exist; nothing compares
/// its <see cref="Id"/>.
/// </summary>
public sealed record NeutralPeopleRecord
{
    public required DefinitionId Id { get; init; }

    /// <summary>The building it lives in. It is neutral, and nobody can destroy it.</summary>
    public required DefinitionId Settlement { get; init; }

    /// <summary>Who walks about at it, and how many of them; null for a people nobody ever sees outside.</summary>
    public DefinitionId? Folk { get; init; }

    /// <summary>See <see cref="Folk"/>.</summary>
    public int FolkCount { get; init; }

    /// <summary>What a Side has to do in a cycle to be liked more: all of it.</summary>
    public ValueList<PeopleWish> Wishes { get; init; } = [];

    /// <summary>What the Side with the flag has of it.</summary>
    public ValueList<PeopleGift> Gifts { get; init; } = [];

    /// <summary>True when a Side that did nothing for it in a cycle is liked less.</summary>
    public bool Forgets { get; init; }

    /// <summary>What falls out of its settlement when that is laid low, once in a match.</summary>
    public GoodAmounts Crates { get; init; } = [];

    /// <summary>The dry river it lives by; null for a people without one.</summary>
    public RiverRecord? River { get; init; }

    /// <summary>The worlds it lives in; empty for all.</summary>
    public ValueList<DefinitionId> Environments { get; init; } = [];

    /// <summary>Its wish of the kind <typeparamref name="T"/>; null without one.</summary>
    internal T? WishOf<T>()
        where T : PeopleWish
    {
        foreach (PeopleWish wish in Wishes)
        {
            if (wish is T found)
            {
                return found;
            }
        }

        return null;
    }

    /// <summary>Every Unit it sends out.</summary>
    internal IEnumerable<DefinitionId> UnitsNeeded => (Folk is DefinitionId folk ? new[] { folk } : []).Concat(Gifts.SelectMany(gift => gift.Units));
}

/// <summary>A river that went away and comes back once: a straight, open strip from edge to edge of the Map.</summary>
/// <param name="Width">How broad it is, in metres.</param>
/// <param name="KeepsFrom">How far from the middle of every HQ its edge stays at least, in metres.</param>
/// <param name="FirstCycle">The first Weather cycle in whose Storm it may come back, and the last.</param>
/// <param name="Harm">What it leaves of whoever stands in it: how much of their HP they lose, in thousandths. It carries them out, and never kills.</param>
public sealed record RiverRecord(float Width, float KeepsFrom, int FirstCycle, int LastCycle, int Harm)
{
    internal bool IsSane => Width > 0f && KeepsFrom >= 0f && FirstCycle >= 1 && LastCycle >= FirstCycle && Harm is >= 0 and < 1000;
}
