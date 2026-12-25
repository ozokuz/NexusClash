using NexusClash.Simulation.Buildings;
using NexusClash.Simulation.Definitions;

namespace NexusClash.Simulation.Matches;

/// <summary>
/// Neighbours (<see cref="NeighboursRecord"/>): the bonus a finished building gets for each finished building of
/// its own Side it touches. It is found from where the buildings stand each time it is asked for, so it changes in
/// the tick one of them is finished, destroyed or put under Deconstruction, and nothing of it is kept but what a Hero adds for a while.
/// </summary>
public sealed partial class Match
{
    /// <summary>What <paramref name="building"/> gets from its neighbours now; null when it is neutral, its Faction has no such rule or it is not finished, or being taken down.</summary>
    internal NeighbourBonus? NeighbourBonusOf(BuildingState building)
    {
        if (!building.IsOperational || building.Side == SideId.Neutral || FactionOf(building.Side).Neighbours is not NeighboursRecord rule)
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

        return NeighbourBonus.Of(rule, Definitions.GetBuilding(building.Definition), count, fitting, building.Conditions.ExtraNeighbours);
    }

    private float NeighbourWorkFactorOf(BuildingState building) => NeighbourBonusOf(building)?.WorkFactor ?? 1f;

    /// <summary>The factor its neighbours put on damage to <paramref name="target"/>; exactly 1 for a Unit.</summary>
    private float NeighbourDamageFactorOf(EntityId target) =>
        _buildingsById.TryGetValue(target, out BuildingState? building) && NeighbourBonusOf(building) is NeighbourBonus bonus ? bonus.DamageTakenFactor : 1f;
}
