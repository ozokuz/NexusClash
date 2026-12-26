using System.Collections.Generic;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Economy;

namespace NexusClash.Simulation.Events;

/// <summary>What contests and rewards may ask of the match and do to it (Match.EventHost.cs). Whatever a new one needs is added here, so that none of them reaches into the match by itself.</summary>
internal interface IEventHost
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
}
