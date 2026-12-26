using NexusClash.Simulation.Buildings;

namespace NexusClash.Simulation.Matches;

/// <summary>What the ways of working that research opens have in common: what each building keeps for them (<see cref="KnowHowState"/>). Each has its rules in a file of its own.</summary>
public sealed partial class Match
{
    private void WalkKnowHow(IStateWalker walker)
    {
        if (Mode.Research == null)
        {
            return;
        }

        foreach (BuildingState building in _buildings)
        {
            building.KnowHow.Walk(walker);
        }
    }

    /// <summary>Ends what <paramref name="building"/> had to do with others of its Side, as it leaves that or the match.</summary>
    private void LeaveKnowHow(BuildingState building) => Untie(building);
}
