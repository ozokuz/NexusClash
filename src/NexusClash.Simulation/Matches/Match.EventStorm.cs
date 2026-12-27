using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using NexusClash.Simulation.Carts;
using NexusClash.Simulation.Events;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Goods;
using NexusClash.Simulation.Movement;
using NexusClash.Simulation.Units;
using NexusClash.Simulation.Weather;

namespace NexusClash.Simulation.Matches;

/// <summary>Map events in a Storm, and what bandits take off the Carts that pass.</summary>
public sealed partial class Match
{
    WeatherPhase? IEventHost.Sky => _weather?.Phase;

    void IEventHost.KeepDry(IReadOnlyList<EntityId> people)
    {
        _long!.Dry.Clear();
        _long.Dry.AddRange(people);
    }

    /// <summary>True for one that a Map event gave a dry place, or that stands in light no Storm comes into.</summary>
    private bool IsDryAtEvent(UnitState unit) => (_long is { Dry.Count: > 0 } && _long.Dry.Contains(unit.Id)) || IsInOwnLight(unit.Position, unit.Side) || IsInShelteredTown(unit.Position, unit.Side) || IsAtShelterOf(unit.Side, unit.Position) || HostOf(unit.Id) != null;

    IReadOnlyList<EntityId> IEventHost.LoadedCartsNear(Vector3 at, float radius) =>
        [.. (_fleet?.Carts ?? []).Where(cart => cart.Place == CartPlace.Road && cart.Load != null && UnitMover.FlatDistance(cart.Position, at) <= radius).Select(cart => cart.Id).OrderBy(id => id.Value)];

    GoodAmount? IEventHost.RobCart(EntityId cart, int most)
    {
        if (_fleet?.Find(cart) is not CartState { Load: GoodAmount load } robbed)
        {
            return null;
        }

        GoodAmount taken = load with { Amount = SimMath.Min(most, load.Amount) };
        NoteLostOnTheWay(robbed, taken.Amount, null);
        _stores!.Note(GoodsFlow.TakenByEvent, [taken]);
        _stores.Shorten(cart, taken.Amount);
        robbed.SetLoad(load.Good, load.Amount - taken.Amount);
        return taken;
    }
}
