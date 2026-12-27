using System.Collections.Generic;
using System.Numerics;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Economy;
using NexusClash.Simulation.Glades;
using NexusClash.Simulation.Goods;
using NexusClash.Simulation.Matches;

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

    /// <summary>Plays <paramref name="card"/>, which names <paramref name="good"/>, on <paramref name="side"/>. It has to be among the <see cref="EventEffect.Cards"/> too.</summary>
    void PlayCard(CardRecord card, SideId side, DefinitionId good);

    /// <summary>Plays <paramref name="card"/>, which has no time of its own, on <paramref name="good"/> until the event closes or <see cref="EndCard"/>. It has to be among the <see cref="ContestRules.Cards"/>.</summary>
    EntityId PlayCardMeanwhile(CardRecord card, DefinitionId good);

    void EndCard(EntityId card);

    /// <summary>The Goods <paramref name="side"/> sold on the Market in the last <paramref name="seconds"/>, in the Market's order.</summary>
    IReadOnlyList<DefinitionId> SoldLately(SideId side, int seconds);

    /// <summary>What one <paramref name="good"/> costs on the Market when nobody trades.</summary>
    Credits NormalPriceOf(DefinitionId good);

    /// <summary>True when nothing of <paramref name="side"/> goes on any more. A Side that was bought goes on, on its owner's Team.</summary>
    bool IsOut(SideId side);

    /// <summary>How much of <paramref name="good"/> lies in the Stockpile of <paramref name="side"/>.</summary>
    int AmountOf(SideId side, DefinitionId good);

    /// <summary>True when a finished building of <paramref name="side"/> gathers, makes or uses up <paramref name="good"/> as it is set now.</summary>
    bool WorksWith(SideId side, DefinitionId good);

    /// <summary>Takes up to <paramref name="amount"/> out of the Stockpile of <paramref name="side"/>, and returns how much that was.</summary>
    int TakeGoods(SideId side, DefinitionId good, int amount);

    /// <summary>Puts <paramref name="amount"/> into the Stockpile of <paramref name="side"/>. What it has no room for is sold at once, as always.</summary>
    void GiveGoods(SideId side, DefinitionId good, int amount);

    /// <summary>Puts <paramref name="amount"/> that <paramref name="side"/> brought back into its Stockpile.</summary>
    void GiveBack(SideId side, DefinitionId good, int amount);

    /// <summary>Where <paramref name="side"/> lives: its first HQ, or another when that is gone. Null without one.</summary>
    Vector3? HomeOf(SideId side);

    /// <summary>Sends out a neutral Unit of <paramref name="definition"/> near <paramref name="from"/>, whom everybody who knows of the event sees through any fog. It leaves with the event.</summary>
    EntityId SendOut(DefinitionId definition, Vector3 from);

    /// <summary>Has <paramref name="walker"/> do <paramref name="goal"/> from now on.</summary>
    void Direct(EntityId walker, NeutralGoal goal);

    /// <summary>Where <paramref name="walker"/> is; null once it left.</summary>
    Vector3? PlaceOf(EntityId walker);

    /// <summary>True for one that is in a building now, such as a Worker in a Shelter: it comes out again.</summary>
    bool IsInside(EntityId walker);

    /// <summary>Takes <paramref name="walker"/> out of the match.</summary>
    void SendAway(EntityId walker);

    /// <summary>The middle of each of the event's places, in their order.</summary>
    IReadOnlyList<Vector3> Places { get; }

    /// <summary>True when the last of its places is fair for everyone, so that it may be worth more than the others.</summary>
    bool EndsFair { get; }

    /// <summary>The Workers that were sent to <paramref name="spot"/>, there or on their way, in Unit id order.</summary>
    IReadOnlyList<EventPost> PostsAt(int spot);

    /// <summary>Gives <paramref name="side"/> Credits that are no sale, so that nobody's Shares get a part of them.</summary>
    void Pay(SideId side, Credits credits);

    /// <summary>Opens the Ramp that was closed so far. Every building behind it pays <paramref name="toll"/> with each settlement from now on, which goes to those of <paramref name="shares"/>.</summary>
    void OpenRamp(Credits toll, IReadOnlyList<WorkShare> shares);

    void GiveClaims(SideId side, int claims);

    /// <summary>Takes Credits from <paramref name="side"/>, whether or not it has them: what is missing is Debt.</summary>
    void Charge(SideId side, Credits credits);

    /// <summary>True when the Market of this match has <paramref name="good"/>.</summary>
    bool Trades(DefinitionId good);

    /// <summary>Puts <paramref name="amount"/> on the Shelf without a seller, so that its price falls.</summary>
    void PutOnShelf(DefinitionId good, int amount);

    /// <summary>Puts <paramref name="claims"/> up for sale to anybody, for <paramref name="price"/> each.</summary>
    void OfferClaims(int claims, Credits price);

    /// <summary>Gives every winner of <paramref name="result"/> its part of <paramref name="goods"/>: at its Camp or where the Glade is, and in a mode with Stockpiles into those.</summary>
    void GiveGoods(ContestResult result, GoodAmounts goods);

    /// <summary>Tells <paramref name="side"/> exactly what is inside <paramref name="count"/> closed Glades: the nearest to the one of <paramref name="result"/>, or where they are called the next.</summary>
    void TellOfGlades(ContestResult result, SideId side, int count, bool waitsForCalm);

    /// <summary>What stands in the middle of the Glade of <paramref name="result"/> becomes a <paramref name="building"/> of <paramref name="side"/>.</summary>
    void SettleInGlade(ContestResult result, SideId side, DefinitionId building, int healthPercent);

    /// <summary><paramref name="guest"/> lives on the steps of <paramref name="side"/>'s HQ and lowers its mood until it finishes a home.</summary>
    void LeaveGuest(SideId side, DefinitionId guest, int moodSteps);

    /// <summary><paramref name="people"/> never talk to <paramref name="side"/> again.</summary>
    void TurnAway(SideId side, DefinitionId people);

    /// <summary>Every neutral people on the Map bears <paramref name="side"/> a grudge, for as long as after an attack.</summary>
    void OffendPeoples(SideId side);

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
