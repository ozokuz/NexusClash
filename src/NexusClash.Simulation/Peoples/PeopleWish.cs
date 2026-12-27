using System;
using System.Collections.Generic;
using NexusClash.Simulation.Definitions;

namespace NexusClash.Simulation.Peoples;

/// <summary>What a people thinks of what a Side did about one of its wishes in the cycle that is over.</summary>
internal enum WishAnswer
{
    Unmet,
    Met,

    /// <summary>The Side did the very thing they can't stand: they bear a grudge.</summary>
    Insulted,
}

/// <summary>How far a Side is with a wish in this cycle.</summary>
/// <param name="Have">What it has of what is wanted, or of what must not be there.</param>
/// <param name="Want">How much of it is wanted. 0 for something that must not be there at all.</param>
/// <param name="IsMet">Whether it would be met if the cycle ended now.</param>
public readonly record struct WishProgress(int Have, int Want, bool IsMet);

/// <summary>
/// Something a people wants of a Side in every Weather cycle, as numbers. Each kind is a record of its own in Peoples/Wishes that judges by itself; nothing else asks which kind it is, but for who shows it.
/// </summary>
public abstract record PeopleWish
{
    /// <summary>How far <paramref name="side"/> is with it now.</summary>
    internal abstract WishProgress ProgressOf(IPeopleHost host, PeopleState people, SideId side);

    /// <summary>What they make of it when a cycle is over. They look at the world as it is then, so what was put right before is forgiven.</summary>
    internal virtual WishAnswer Judge(IPeopleHost host, PeopleState people, SideId side) => ProgressOf(host, people, side).IsMet ? WishAnswer.Met : WishAnswer.Unmet;

    /// <summary>False when it asks for something that nobody has in a match with these <paramref name="goods"/>: then the people doesn't live there.</summary>
    internal virtual bool CanBeMet(IReadOnlySet<DefinitionId> goods) => true;

    /// <summary>The buildings a Side needs for it, which nobody can place where no such people lives.</summary>
    internal virtual IEnumerable<DefinitionId> Buildings => [];

    internal abstract void RequireSane(string owner, MatchModeRecord mode, NeutralPeopleRecord people);

    private protected static void Require(bool isSane, string owner)
    {
        if (!isSane)
        {
            throw new ArgumentException($"A wish of {owner} has a number that makes no sense, or can't work in this mode.");
        }
    }
}

/// <summary>Something the Side with the flag of a people has for as long as the flag is up, as numbers. What does it asks for the record of its kind (<see cref="Matches.Match.GiftOf{T}(SideId)"/>).</summary>
public abstract record PeopleGift
{
    /// <summary>The Units it needs.</summary>
    internal virtual IEnumerable<DefinitionId> Units => [];

    internal abstract void RequireSane(string owner, MatchModeRecord mode, NeutralPeopleRecord people);

    private protected static void Require(bool isSane, string owner)
    {
        if (!isSane)
        {
            throw new ArgumentException($"A gift of {owner} has a number that makes no sense, or can't work in this mode.");
        }
    }
}
