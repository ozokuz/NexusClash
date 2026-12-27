using NexusClash.Simulation.Buildings;
using NexusClash.Simulation.Glades;
using NexusClash.Simulation.Glades.Ruins;

namespace NexusClash.Simulation.Matches;

/// <summary>The Mould: the only place of its Side that makes its Good (<see cref="MakeAlone"/>).</summary>
public sealed partial class Match
{
    /// <summary>True while <paramref name="building"/> stands still because a Ruin of its Side makes the same Good.</summary>
    private bool IsMadeInMould(BuildingState building)
    {
        foreach ((BuildingState ruin, RuinRecord rule) in _ruins)
        {
            if (rule is MakeAlone && ruin.Side == building.Side && ruin != building && ruin.IsAlive && ActiveRecipeOf(ruin) is { } made && ActiveRecipeOf(building)?.MainGood == made.MainGood)
            {
                return true;
            }
        }

        return false;
    }
}
