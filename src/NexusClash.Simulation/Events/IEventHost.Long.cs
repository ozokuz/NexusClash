using System.Numerics;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Goods;

namespace NexusClash.Simulation.Events;

/// <summary>What events ask of a match with open country (Match.EventCountry.cs, Match.WhiteStones.cs).</summary>
internal partial interface IEventHost
{
    /// <summary>Puts a ring round <paramref name="center"/> for the event that asks: white stones in which nobody fights, or an arena whose people fight only each other. It goes with the event, white stones a while later.</summary>
    void PutRing(Vector3 center, float radius, bool isArena);

    /// <summary>Lays <paramref name="goods"/> on the ground at <paramref name="at"/>, where anybody may take them.</summary>
    void Lay(GoodAmounts goods, Vector3 at);

    /// <summary>Gives <paramref name="side"/> <paramref name="renown"/>, or takes some with a number below 0.</summary>
    void GiveRenown(SideId side, int renown);

    /// <summary>How often the event that asks closed with nobody there so far.</summary>
    int TimesUnanswered { get; }

    /// <summary>Where one can stand near <paramref name="from"/>.</summary>
    Vector3 OpenPlaceNear(Vector3 from);
}
