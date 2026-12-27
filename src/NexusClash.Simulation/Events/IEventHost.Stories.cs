using NexusClash.Simulation.Matches;
using System.Numerics;
using NexusClash.Simulation.Definitions;

namespace NexusClash.Simulation.Events;

/// <summary>What the steps of a chain ask of the match (Match.Stories.cs).</summary>
internal partial interface IEventHost
{
    /// <summary>The event that asks.</summary>
    DefinitionId Event { get; }

    /// <summary>The story of the match, which the event that asks is a step of.</summary>
    T StoryAs<T>()
        where T : Story;

    /// <summary>Brings a neutral <paramref name="unit"/> to life near <paramref name="at"/> that stays when the event is over.</summary>
    EntityId BringUp(DefinitionId unit, Vector3 at);

    /// <summary>The Cart of <paramref name="side"/> on a road that is nearest to <paramref name="from"/>; null when none is.</summary>
    Vector3? CartOnRoadNear(SideId side, Vector3 from);

    /// <summary>Fells up to <paramref name="count"/> buildings of <paramref name="side"/>, but no HQ: the nearest to <paramref name="at"/>. Returns how many that were.</summary>
    int FellBuildings(SideId side, Vector3 at, int count);

    /// <summary>What was decided about the story before the match: the same stream each time it is asked for, from the Event seed.</summary>
    MatchRandom StoryRandom { get; }

    /// <summary>The settlement of a neutral people that all homes are about as far from; null without any.</summary>
    Vector3? FairestSettlement { get; }

    /// <summary>True when the match has <paramref name="good"/> at all.</summary>
    bool HasGood(DefinitionId good);

    /// <summary>For so many Weather cycles nobody from outside comes: no event is called, and the peoples keep their gifts to themselves.</summary>
    void KeepAway(int weatherCycles);
}
