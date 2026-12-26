using System.Collections.Generic;
using System.Numerics;
using NexusClash.Simulation.Buildings;
using NexusClash.Simulation.Glades;
using NexusClash.Simulation.Glades.Ruins;
using NexusClash.Simulation.Goods;

namespace NexusClash.Simulation.Matches;

/// <summary>The Deep Cellar, out of which everything within its circle is supplied (<see cref="ShareGoods"/>). It doesn't know about Sides.</summary>
public sealed partial class Match
{
    private void TickCellars()
    {
        foreach ((BuildingState ruin, RuinRecord rule) in _ruins)
        {
            if (rule is not ShareGoods shares || !ruin.IsAlive || (_tick + ruin.Id.Value) % TicksOf(shares.EverySeconds) != 0 || _stores?.At(ruin.Id) is not { Depot: not null } cellar)
            {
                continue;
            }

            List<BuildingStores> circle = [];
            foreach (BuildingState building in _buildings)
            {
                if (building.IsAlive && DistanceToEdge(building, ruin.Position) <= shares.Cells * BuildGrid.CellSize && _stores.At(building.Id) is BuildingStores stores)
                {
                    circle.Add(stores);
                }
            }

            _stores.ShareAmong(circle, cellar);
        }
    }

    /// <summary>In the morning after a Storm some of it is gone. Nobody has seen who takes it.</summary>
    private void RobCellars()
    {
        foreach ((BuildingState ruin, RuinRecord rule) in _ruins)
        {
            if (rule is ShareGoods shares && ruin.IsAlive && _stores?.At(ruin.Id) is { Depot: not null } cellar)
            {
                _stores.Lose(cellar, shares.GonePerMille);
            }
        }
    }
}
