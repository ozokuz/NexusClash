using System;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Matches;

namespace NexusClash.Simulation.Peoples;

/// <summary>What the wishes of peoples may ask of the match (Match.Peoples.cs). Whatever a new one needs is added here, so that none of them reaches into the match by itself.</summary>
internal interface IPeopleHost
{
    /// <summary>The Weather cycle that is on, from 1.</summary>
    int Cycle { get; }

    /// <summary>True while no people gives anything.</summary>
    bool GivesNothing { get; }

    /// <summary>True for two Sides of different Teams that are both in the match.</summary>
    bool AreRivals(SideId one, SideId other);

    /// <summary>A number for something that Orders name.</summary>
    EntityId NewId();

    /// <summary>True when <paramref name="side"/> could pay <paramref name="amount"/> of <paramref name="good"/> now.</summary>
    bool HasGoods(SideId side, DefinitionId good, int amount);

    /// <summary>Brings up to <paramref name="amount"/> of <paramref name="good"/> from the stores of <paramref name="from"/> to those of <paramref name="to"/>, and returns how much that was.</summary>
    int Collect(SideId from, SideId to, DefinitionId good, int amount);

    /// <summary>Gives <paramref name="side"/> Renown, or takes some.</summary>
    void GiveRenown(SideId side, int renown);

    /// <summary>Lets <paramref name="side"/> hear <paramref name="news"/> of <paramref name="people"/>.</summary>
    void Tell(PeopleState people, SideId side, PeopleNews news);

    /// <summary><paramref name="people"/> bears <paramref name="side"/> a grudge from now on, for what it did about <paramref name="wish"/>.</summary>
    void TakeOffence(PeopleState people, SideId side, PeopleWish wish);

    /// <summary>How many finished or unfinished buildings of <paramref name="side"/> stand in the dry river of <paramref name="people"/>, and how many cells of road it laid there.</summary>
    int ThingsInRiverOf(PeopleState people, SideId side);

    /// <summary>How many finished buildings of the kind <paramref name="building"/> <paramref name="side"/> has.</summary>
    int CountOf(SideId side, DefinitionId building);

    /// <summary>How many finished buildings that <paramref name="counts"/> says yes to <paramref name="side"/> has within <paramref name="range"/> metres of the settlement of <paramref name="people"/>.</summary>
    int CountNear(PeopleState people, SideId side, Func<BuildingRecord, bool> counts, float range);

    /// <summary>How many crossings of roads are <paramref name="side"/>'s, and how many of those have a finished <paramref name="lamp"/> of its own within <paramref name="reach"/> metres.</summary>
    (int Crossings, int Lit) CrossingsOf(SideId side, DefinitionId lamp, float reach);
}
