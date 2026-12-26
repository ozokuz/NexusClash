using System.Numerics;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Matches;
using NexusClash.Simulation.Movement;

namespace NexusClash.Simulation.Views;

/// <summary>Where a colony counts and where the main HQ does, read from a view: the same answer as the match gives (Match.Colonies.cs).</summary>
public static class ColonyPlaces
{
    /// <summary>How far the Side of <paramref name="own"/> has come at <paramref name="place"/>, with what its Faction can do as <paramref name="rights"/> say.</summary>
    public static SideProgress ProgressAt(this MatchView view, SideView own, BuildRights rights, Vector3 place)
    {
        if (own.Tier?.Colony?.Upgrade is not TierUpgradeView colony || !view.TryGetBuilding(colony.Hq, out BuildingView hq))
        {
            return own.Progress;
        }

        float distance = UnitMover.FlatDistance(hq.Position, place);
        foreach (BuildingView building in view.Buildings)
        {
            if (building.Tier != null && building.Side == own.Side && building.Id != hq.Id && building.IsUnderConstruction != true && UnitMover.FlatDistance(building.Position, place) <= distance)
            {
                return own.Progress;
            }
        }

        return own.ColonyProgress(rights.Research) ?? own.Progress;
    }
}
