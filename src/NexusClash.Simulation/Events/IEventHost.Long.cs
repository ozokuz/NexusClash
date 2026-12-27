using System.Collections.Generic;
using System.Numerics;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Goods;
using NexusClash.Simulation.Matches;
using NexusClash.Simulation.Peoples;

namespace NexusClash.Simulation.Events;

/// <summary>Somebody near a place of an event.</summary>
/// <param name="Fights">True for one with a weapon.</param>
internal readonly record struct PersonNear(EntityId Unit, SideId Side, bool IsHero, bool Fights);

/// <summary>What events ask of a match with open country (Match.EventCountry.cs, Match.WhiteStones.cs).</summary>
internal partial interface IEventHost
{
    /// <summary>Puts a ring round <paramref name="center"/> for the event that asks: white stones in which nobody fights, or an arena whose people fight only each other. It goes with the event, white stones a while later.</summary>
    void PutRing(Vector3 center, float radius, bool isArena);

    /// <summary>The Heroes that came to the end of their health in an arena since this was asked last. They are alive, by a hair.</summary>
    IReadOnlyList<EntityId> TakeBeaten();

    /// <summary>Puts <paramref name="hero"/> down <paramref name="distance"/> metres from <paramref name="center"/>. The arena is closed to it from now on, and for <paramref name="silentSeconds"/> it can use no abilities.</summary>
    void ThrowOut(EntityId hero, Vector3 center, float distance, int silentSeconds);

    /// <summary>Lays <paramref name="goods"/> on the ground at <paramref name="at"/>, where anybody may take them.</summary>
    void Lay(GoodAmounts goods, Vector3 at);

    /// <summary>Lays <paramref name="goods"/> on the ground before the HQ at <paramref name="hq"/>.</summary>
    void LayBeforeHq(GoodAmounts goods, Vector3 hq);

    /// <summary>Gives <paramref name="side"/> <paramref name="renown"/>, or takes some with a number below 0.</summary>
    void GiveRenown(SideId side, int renown);

    /// <summary>The people nearest to the Glade of <paramref name="result"/> likes every winner <paramref name="liking"/> more, or less with a number below 0.</summary>
    void ImpressNeighbours(ContestResult result, int liking);

    /// <summary>Remembers that <paramref name="side"/> did something to everybody that a neutral people may hear complaints of.</summary>
    void NoteOffence(SideId side, OffenceKind offence);

    /// <summary>How many more people <paramref name="side"/> has a bed for now.</summary>
    int FreeBedsOf(SideId side);

    /// <summary>The next one to come to each home of <paramref name="side"/> comes at once, when there is room.</summary>
    void HurryArrivals(SideId side);

    /// <summary>How often the event that asks closed with nobody there so far.</summary>
    int TimesUnanswered { get; }

    /// <summary>A way across the Map from edge to edge through <paramref name="middle"/>, which passes every home at as equal a distance as there is: where it comes in, the middle, and where it goes out.</summary>
    IReadOnlyList<Vector3> WayAcross(Vector3 middle);

    /// <summary>The people of any Side within <paramref name="radius"/> of <paramref name="at"/> who are on their feet, in Unit id order.</summary>
    IReadOnlyList<PersonNear> PeopleNear(Vector3 at, float radius);

    /// <summary>Who attacked <paramref name="walker"/> last; null when nobody did.</summary>
    EntityId? AttackerOf(EntityId walker);

    /// <summary>Whose <paramref name="unit"/> is; null for what is neutral or gone.</summary>
    SideId? SideOf(EntityId unit);

    /// <summary>Has <paramref name="guard"/>, a neutral one that strikes back, go for <paramref name="foe"/> as if that had attacked it.</summary>
    void SetOn(EntityId guard, EntityId foe);

    /// <summary>Where one can stand near <paramref name="from"/>.</summary>
    Vector3 OpenPlaceNear(Vector3 from);

    /// <summary>The place nearest to <paramref name="goal"/>, on the straight way from there to <paramref name="from"/>, that one can walk to from <paramref name="from"/>.</summary>
    Vector3 PlaceWithinReach(Vector3 goal, Vector3 from);
}
