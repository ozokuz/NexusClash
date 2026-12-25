using Godot;
using NexusClash.Entities.Buildings;
using NexusClash.Match;
using NexusClash.Simulation;
using NexusClash.Simulation.Buildings;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Matches;
using NexusClash.Simulation.Orders;
using NexusClash.Simulation.Views;
using NexusClash.Systems.Construction;
using NexusClash.World;

namespace NexusClash.Tools;

/// <summary>A row of buildings that share edges, for screenshots and tests: Cyan's wood Station, room for a Metal Factory, and Orange's ore Station.</summary>
public static class NeighbourhoodStaging
{
    /// <summary>The placement ghost of a Metal Factory between the two Stations.</summary>
    public const string PreviewShot = "hud_neighbours";

    /// <summary>The factory selected, with Orange's Ore coming over the fence, beside a Station that is being made Bigger.</summary>
    public const string FenceShot = "hud_fence";

    /// <summary>From the middle of the 4 by 4 factory to that of a 3 by 3 Station flush beside it.</summary>
    private static readonly Vector3 _toEast = new(3.5f, 0f, 0.5f);
    private static readonly Vector3 _toWest = new(-3.5f, 0f, 0.5f);

    public static bool IsNeighbourhoodShot(string shotId) => shotId is PreviewShot or FenceShot;

    /// <summary>Stages <paramref name="shotId"/> in <paramref name="arena"/> and returns the point to look at.</summary>
    public static Vector3 Stage(ArenaBuildResult arena, string shotId)
    {
        MatchController match = arena.MatchController;
        match.RunTicks(1);
        MatchStaging.SetGoods(match, SideId.Cyan, StagedGoods.Of(60, 60, 20, 24, 0));
        MatchStaging.SetGoods(match, SideId.Orange, StagedGoods.Of(60, 60, 20, 24, 0));
        if (StageStations(match, arena.PlayerHq.GlobalPosition + new Vector3(9f, 0f, 2f)) is not Vector3 middle)
        {
            GD.PushError("[ScreenshotCapture] No room for a row of neighbours.");
            return arena.PlayerHq.GlobalPosition;
        }

        if (shotId == FenceShot)
        {
            EntityId factory = MatchStaging.AddFinished(match, SideId.Cyan, BuildingIds.MetalFactory, middle);
            match.RunTicks(1);
            foreach (FenceView fence in match.LastView!.Fences)
            {
                match.Submit(SideId.Orange, MatchOrder.AgreeFence(SideId.Orange, fence.Maker, fence.User, fence.Good), _ => { });
                match.Submit(MatchOrder.AgreeFence(SideId.Cyan, fence.Maker, fence.User, fence.Good));
            }

            foreach (Building station in match.GetBuildings(SideId.Cyan))
            {
                if (station.Type == BuildingIds.WoodStation)
                {
                    match.Submit(MatchOrder.MakeBigger(SideId.Cyan, station.Id));
                }
            }

            match.RunTicks(40);
            if (match.TryGetBuilding(factory, out Building? selected))
            {
                arena.PlayerInput.Selection.SelectSingleBuilding(selected);
            }
        }

        return middle;
    }

    /// <summary>Stands both Stations near <paramref name="preferred"/> and returns the middle of the place between them; null when there is no room.</summary>
    public static Vector3? StageStations(MatchController match, Vector3 preferred)
    {
        for (int ring = 0; ring <= 16; ring++)
        {
            for (int step = 0; step < 16; step++)
            {
                float angle = step * Mathf.Tau / 16f;
                Vector3 near = preferred + (new Vector3(Mathf.Cos(angle), 0f, Mathf.Sin(angle)) * ring);
                if (SpotAt(match, BuildingIds.MetalFactory, near) is not Vector3 middle
                    || SpotAt(match, BuildingIds.WoodStation, middle + _toWest) is not Vector3 west || !IsAt(west, middle + _toWest)
                    || SpotAt(match, BuildingIds.OreStation, middle + _toEast) is not Vector3 east || !IsAt(east, middle + _toEast))
                {
                    continue;
                }

                MatchStaging.AddFinished(match, SideId.Cyan, BuildingIds.WoodStation, west);
                MatchStaging.AddFinished(match, SideId.Orange, BuildingIds.OreStation, east);
                return middle;
            }
        }

        return null;
    }

    private static Vector3? SpotAt(MatchController match, DefinitionId type, Vector3 near)
    {
        PlacementValidationResult check = BuildingPlacementService.ValidatePlacement(SideId.Cyan, type, near, match, purpose: PlacementPurpose.Stake);
        return check.IsValid ? check.PlacementPosition : null;
    }

    private static bool IsAt(Vector3 spot, Vector3 wanted) => new Vector2(spot.X - wanted.X, spot.Z - wanted.Z).Length() < 0.1f;
}
