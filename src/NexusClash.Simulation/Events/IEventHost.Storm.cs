using System.Collections.Generic;
using System.Numerics;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Goods;
using NexusClash.Simulation.Matches;
using NexusClash.Simulation.Weather;

namespace NexusClash.Simulation.Events;

/// <summary>What events ask of the Weather, and of the Carts that pass (Match.EventStorm.cs).</summary>
internal partial interface IEventHost
{
    /// <summary>The phase of the Weather now; null in a mode without any.</summary>
    WeatherPhase? Sky { get; }

    /// <summary>From now on no Storm harms <paramref name="people"/>, and nobody else has a dry place at an event.</summary>
    void KeepDry(IReadOnlyList<EntityId> people);

    /// <summary>The Carts with something on them within <paramref name="radius"/> of <paramref name="at"/> that are on their way, in entity id order.</summary>
    IReadOnlyList<EntityId> LoadedCartsNear(Vector3 at, float radius);

    /// <summary>Takes up to <paramref name="most"/> off <paramref name="cart"/>, and returns what that was. It is gone from the match until somebody lays it down again.</summary>
    GoodAmount? RobCart(EntityId cart, int most);
}
