using Godot;
using NexusClash.Entities.Buildings;
using NexusClash.Simulation;
using NexusClash.Simulation.Buildings;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Orders;
using NexusClash.Simulation.Views;
using NexusClash.Systems.Construction;
using NexusClash.World;

namespace NexusClash.Match;

/// <summary>Stakes and buildings on Claims for screenshots and tests, through the Orders a player gives.</summary>
public static class LandStaging
{
    /// <summary>Runs the match no longer than this for a Worker to get to its stake.</summary>
    private const int MostTicks = 1200;

    /// <summary>The nearest place to <paramref name="preferred"/>, within a few metres, where <paramref name="side"/> could stake <paramref name="type"/>; null when there is none.</summary>
    public static PlacementValidationResult? FindSpot(MatchController match, SideId side, DefinitionId type, Vector3 preferred)
    {
        for (int ring = 0; ring <= 12; ring++)
        {
            int steps = ring == 0 ? 1 : 12;
            for (int step = 0; step < steps; step++)
            {
                float angle = step * Mathf.Tau / steps;
                Vector3 candidate = preferred + (new Vector3(Mathf.Cos(angle), 0f, Mathf.Sin(angle)) * ring);
                PlacementValidationResult check = BuildingPlacementService.ValidatePlacement(side, type, candidate, match, purpose: PlacementPurpose.Stake);
                if (check.IsValid)
                {
                    return check;
                }
            }
        }

        return null;
    }

    /// <summary>
    /// Sends a Worker of <paramref name="side"/> to stake <paramref name="type"/> near <paramref name="preferred"/> and runs the match until it did.
    /// Returns the Construction site it starts there, or null when the Side can't pay yet and only the stake stands.
    /// </summary>
    public static Building? Stake(MatchController match, SideId side, DefinitionId type, Vector3 preferred)
    {
        if (FindSpot(match, side, type, preferred) is not PlacementValidationResult spot)
        {
            return null;
        }

        match.Submit(MatchOrder.SetStake(side, StakePlacement.SettersOf(match, side, []), type, spot.Placement));
        for (int tick = 0; tick < MostTicks; tick++)
        {
            match.RunTicks(1);
            foreach (Building building in match.GetBuildings(side))
            {
                if (building.Type == type && building.IsUnderConstruction && building.GlobalPosition.DistanceTo(spot.PlacementPosition) < 1f)
                {
                    return building;
                }
            }

            foreach (StakeView stake in match.LastView?.Land?.Stakes ?? [])
            {
                if (stake.Side == side && stake.Overlaps(spot.PlacementPosition.ToNumerics(), 0.5f, 0.5f))
                {
                    return null;
                }
            }
        }

        return null;
    }
}
