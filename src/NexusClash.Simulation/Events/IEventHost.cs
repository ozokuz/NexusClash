using System.Collections.Generic;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Economy;
using NexusClash.Simulation.Glades;
using NexusClash.Simulation.Goods;

namespace NexusClash.Simulation.Events;

/// <summary>What contests and rewards may ask of the match and do to it (Match.EventHost.cs). Whatever a new one needs is added here, so that none of them reaches into the match by itself.</summary>
internal partial interface IEventHost
{
    long Tick { get; }

    /// <summary>The draws of the event itself, from the Event seed. What else happens in the match never changes them.</summary>
    MatchRandom Random { get; }

    IReadOnlyList<SideId> Sides { get; }

    TeamId TeamOf(SideId side);

    /// <summary>What one <paramref name="good"/> costs on the Market now.</summary>
    Credits PriceOf(DefinitionId good);

    /// <summary>The Goods on the Market that every Side can make on this Map and that cost <paramref name="least"/> to <paramref name="most"/> Credits normally, in the Market's order.</summary>
    IReadOnlyList<DefinitionId> GoodsForAll(int least, int most);

    /// <summary>Pays <paramref name="side"/> for Goods it gave: whoever holds its Shares gets a part, as of a sale.</summary>
    void PayForGoods(SideId side, Credits credits);

    /// <summary>Plays <paramref name="card"/> on <paramref name="good"/> for everybody. It has to be among the <see cref="EventEffect.Cards"/> of the effect that does so.</summary>
    void PlayCard(CardRecord card, DefinitionId good);

    /// <summary>Gives every winner of <paramref name="result"/> its part of <paramref name="goods"/>: at its Camp or where the Glade is, and in a mode with Stockpiles into those.</summary>
    void GiveGoods(ContestResult result, GoodAmounts goods);

    /// <summary>Tells <paramref name="side"/> exactly what is inside <paramref name="count"/> closed Glades: the nearest to the one of <paramref name="result"/>, or where they are called the next.</summary>
    void TellOfGlades(ContestResult result, SideId side, int count, bool waitsForCalm);

    /// <summary>What stands in the middle of the Glade of <paramref name="result"/> becomes a <paramref name="building"/> of <paramref name="side"/>.</summary>
    void SettleInGlade(ContestResult result, SideId side, DefinitionId building);

    /// <summary><paramref name="guest"/> lives on the steps of <paramref name="side"/>'s HQ and lowers its mood until it finishes a home.</summary>
    void LeaveGuest(SideId side, DefinitionId guest, int moodSteps);

    /// <summary><paramref name="people"/> never talk to <paramref name="side"/> again.</summary>
    void TurnAway(SideId side, DefinitionId people);

    /// <summary>Gives <paramref name="side"/> <paramref name="claims"/> more Claims for nothing.</summary>
    void GiveClaims(SideId side, int claims);

    /// <summary>Sends <paramref name="count"/> neutral <paramref name="unit"/> that belong to the Glade of <paramref name="result"/> from <paramref name="from"/>, each with <paramref name="task"/>.</summary>
    void SendCreatures(ContestResult result, DefinitionId unit, int count, GladePoint from, CreatureTask task);

    /// <summary>Gives every creature of the Glade <paramref name="task"/> in place of what it does.</summary>
    void DirectCreatures(ContestResult result, CreatureTask task);

    /// <summary>Nobody gets through the lanes of the Glade for that long, or only as long as a creature of it lives.</summary>
    void ShutLanes(ContestResult result, int seconds, int weatherCycles, bool needsCreature);

    /// <summary>The winner's crew carries <paramref name="count"/> of <paramref name="burden"/> to the HQ of <paramref name="to"/>.</summary>
    void HandOut(ContestResult result, BurdenRecord burden, int count, Whose to);

    /// <summary>The <paramref name="count"/> buildings of <paramref name="whose"/> nearest the Glade stand still for a while.</summary>
    void HoldUpBuildings(ContestResult result, Whose whose, int count, int seconds);
}
