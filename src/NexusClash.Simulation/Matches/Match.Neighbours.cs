using NexusClash.Simulation.Buildings;
using NexusClash.Simulation.Definitions;

namespace NexusClash.Simulation.Matches;

/// <summary>
/// Neighbours (<see cref="NeighboursRecord"/>): the bonus a finished building gets for each finished building of
/// its own Side it touches. It is found from where the buildings stand each time it is asked for, so it changes in
/// the tick one of them is finished, destroyed or put under Deconstruction, and nothing of it is kept.
/// </summary>
public sealed partial class Match
{
    /// <summary>What <paramref name="building"/> gets from its neighbours now; null when its Faction has no such rule or it is not finished, or being taken down.</summary>
    internal NeighbourBonus? NeighbourBonusOf(BuildingState building)
    {
        if (!building.IsOperational || FactionOf(building.Side).Neighbours is not NeighboursRecord rule)
        {
            return null;
        }

        int count = 0;
        int fitting = 0;
        foreach (BuildingState other in _buildings)
        {
            if (other.Side == building.Side && other.IsOperational && other.Id != building.Id
                && BuildGridTouch.Touches(building.Position, building.Footprint, other.Position, other.Footprint))
            {
                count++;
                fitting += rule.Fit(building.Definition, other.Definition) ? 1 : 0;
            }
        }

        return NeighbourBonus.Of(rule, Definitions.GetBuilding(building.Definition), count, fitting);
    }

    private float NeighbourWorkFactorOf(BuildingState building) => NeighbourBonusOf(building)?.WorkFactor ?? 1f;

    /// <summary>What of <paramref name="amount"/> damage is left once the neighbours of <paramref name="building"/> took their part.</summary>
    private int AfterNeighbours(BuildingState building, int amount) =>
        NeighbourBonusOf(building) is NeighbourBonus bonus ? Scaled(amount, bonus.DamageTakenFactor) : amount;
}
