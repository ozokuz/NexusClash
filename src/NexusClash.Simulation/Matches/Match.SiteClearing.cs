using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using NexusClash.Simulation.Buildings;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Navigation;
using NexusClash.Simulation.Roads;
using NexusClash.Simulation.Units;

namespace NexusClash.Simulation.Matches;

/// <summary>
/// Sites and roads on pieces of a fill. A Construction site there waits for its ground (<see cref="BuildingState.WaitsForGround"/>): it keeps the place, but stands in
/// nobody's way and doesn't grow until its Workers have cleared the pieces, which they do before they build. A road becomes a plan there for every Faction,
/// and whoever works on it clears each cell first. What has to be there at once, moves or is carried goes only where nothing stands.
/// </summary>
public sealed partial class Match
{
    /// <summary>The padding that lets what only touches along an edge stand beside each other: float slack, far below a cell.</summary>
    private const float Flush = -0.01f;

    /// <summary>True when Workers clear pieces of a fill for a <paramref name="building"/>, so that those don't keep it from being placed for <paramref name="purpose"/>.</summary>
    public static bool IsClearedFor(EnvironmentRecord environment, BuildingRecord building, PlacementPurpose purpose)
    {
        System.ArgumentNullException.ThrowIfNull(environment);
        System.ArgumentNullException.ThrowIfNull(building);
        return environment.Fills.Count > 0 && building.ConstructionSeconds > 0f && !IsRoof(building) && purpose is PlacementPurpose.Site or PlacementPurpose.Stake or PlacementPurpose.Cell;
    }

    /// <summary>True when a building of <paramref name="definition"/> at <paramref name="placement"/> would stand on pieces that <paramref name="side"/> knows of, so that its Workers had to clear them first.</summary>
    public bool NeedsClearing(SideId side, DefinitionId definition, BuildPlacement placement) => SecondsToClear(side, definition, placement) > 0f;

    /// <summary>How long one Worker would take to clear the pieces that <paramref name="side"/> knows of on the ground of such a building; 0 for open ground.</summary>
    internal float SecondsToClear(SideId side, DefinitionId definition, BuildPlacement placement)
    {
        if (!HasFills || !Definitions.HasBuilding(definition))
        {
            return 0f;
        }

        BuildingRecord record = Definitions.GetBuilding(definition);
        NavFootprint ground = new(BuildGrid.CenterOf(record, placement), BuildGrid.FootprintOf(record, placement.Rotation));
        float seconds = 0f;
        foreach (DepositState piece in PiecesInWayOf(ground))
        {
            seconds += StandsFor(side, piece) ? piece.Fill!.SecondsToRemove : 0f;
        }

        return seconds;
    }

    /// <summary>True for a <paramref name="piece"/> of a fill that a building on <paramref name="ground"/> can't stand beside, over or under.</summary>
    internal static bool IsInWayOf(NavFootprint ground, Vector3 piece, Vector2 footprint, float padding) =>
        SimMath.Abs(ground.Center.X - piece.X) < ((ground.Size.X + footprint.X) * 0.5f) + padding
        && SimMath.Abs(ground.Center.Z - piece.Z) < ((ground.Size.Y + footprint.Y) * 0.5f) + padding;

    /// <summary>The standing pieces, known or not, that a building on <paramref name="ground"/> needs gone.</summary>
    private List<DepositState> PiecesInWayOf(NavFootprint ground)
    {
        float padding = Definitions.Rules.PlacementDepositClearancePadding;
        return PiecesOn(ground, padding);
    }

    private List<DepositState> PiecesOn(NavFootprint ground, float padding = Flush) => !HasFills ? [] :
    [
        .. _deposits.Touching(ground.Center, (ground.Size.X * 0.5f) + padding, (ground.Size.Y * 0.5f) + padding)
            .Where(deposit => deposit.Fill != null && !deposit.IsDepleted && IsInWayOf(ground, deposit.Position, deposit.Footprint, padding)),
    ];

    /// <summary>Puts a new or cleared <paramref name="building"/> in everybody's way, or has it wait while pieces stand on its ground.</summary>
    private void ClaimGround(BuildingState building)
    {
        if (!building.IsSolid)
        {
            return;
        }

        building.WaitsForGround = building.IsUnderConstruction && PiecesInWayOf(building.NavFootprint).Count > 0;
        if (!building.WaitsForGround)
        {
            building.Way = [];
            Pathfinder.SetFootprint(building.Id, building.NavFootprint);
        }
    }

    /// <summary>One tick of a Worker of a <paramref name="site"/> that waits for its ground. When it can't get to any piece it looks for another way, and gives up without one, as at a site it can't reach.</summary>
    private void TickSiteClearing(UnitState worker, BuildingState site)
    {
        NavFootprint ground = site.NavFootprint;
        if (PieceClearedBy(worker.Id) is null && PiecesInWayOf(ground).Count == 0)
        {
            // The site takes its ground in its own turn.
            return;
        }

        worker.Builder!.Phase = BuilderPhase.MovingToConstructionSite;
        float padding = Definitions.Rules.PlacementDepositClearancePadding;
        if (TickClearing(
                worker, () => PiecesToClearFor(site), piece => (!piece.IsDepleted && IsInWayOf(ground, piece.Position, piece.Footprint, padding)) || (site.Way.Contains(piece.Id) && StandsFor(site.Side, piece)))
            || PiecesInWayOf(ground).Count == 0 || TryTakeWayFrom(worker, site))
        {
            return;
        }

        HandleConstructionEnded(worker);
        if (site.Builders.Count == 0)
        {
            NoteWayLost(site);
        }
    }

    /// <summary>
    /// A way for <paramref name="unit"/> to where it can work on <paramref name="ground"/>: beside it, or where pieces of a fill keep it from there, to one of them. No way when it is there already.
    /// </summary>
    private bool TryFindWayToGround(UnitState unit, NavFootprint ground, out bool isThere, out Vector3 point, out Vector3[]? path)
    {
        float reach = InteractionReachOf(unit);
        (point, path) = (unit.Position, null);
        isThere = IsWithinReach(unit, ClosestEdgePoint(ground.Center, ground.Size, unit.Position), reach);
        if (isThere || TryFindInteractionPoint(unit, ground.Center, ground.Size, reach, out point, out path))
        {
            return true;
        }

        if (!TryChoosePiece(unit, PiecesInWayOf(ground), out _, out point, out path))
        {
            return false;
        }

        isThere = path == null;
        return true;
    }

    // Roads.

    /// <summary>
    /// The part of a tick in which <paramref name="unit"/> clears its cell for a road. False when nothing stands there and it can go on with the road itself.
    /// </summary>
    private bool TickRoadClearing(RoadNetwork roads, UnitState unit, RoadJob job)
    {
        if (!HasFills)
        {
            return false;
        }

        NavFootprint ground = CellGround(roads, job.Cell);
        if (PiecesOn(ground).Count == 0)
        {
            return false;
        }

        if (!TickClearing(unit, () => PiecesOn(ground), piece => !piece.IsDepleted && IsInWayOf(ground, piece.Position, piece.Footprint, Flush)))
        {
            GoOnAlongTheRim(roads, unit, job.Cell);
        }

        return true;
    }

    /// <summary>
    /// <paramref name="unit"/> can't get to the cell of its road at <paramref name="from"/>, which lies deeper in a wood: it goes to a planned one it can get to, also when others are at that,
    /// waits while they open the way, or gives up.
    /// </summary>
    private void GoOnAlongTheRim(RoadNetwork roads, UnitState unit, int from)
    {
        List<DepositState> pieces = [];
        List<int> planned = [];
        float reach = roads.Rules.WorkReach;
        foreach (int cell in roads.PlansOf(unit.Side).Keys)
        {
            if (FlatDistanceSquared(roads.CenterOf(cell), roads.CenterOf(from)) <= reach * reach)
            {
                planned.Add(cell);
                foreach (DepositState piece in PiecesOn(CellGround(roads, cell)))
                {
                    if (!pieces.Contains(piece))
                    {
                        pieces.Add(piece);
                    }
                }
            }
        }

        if (TryChoosePiece(unit, pieces, out DepositState? next, out _, out _))
        {
            roads.SetJob(unit.Id, planned.Find(cell => IsInWayOf(CellGround(roads, cell), next.Position, next.Footprint, Flush)));
            return;
        }

        if (pieces.Count > 0 && IsWayAboutToOpen(unit, piece => !piece.IsDepleted && pieces.Contains(piece)))
        {
            unit.RepathCooldown = Definitions.Rules.WorkerRepathSeconds;
            return;
        }

        EndRoadJob(roads, unit);
    }

    /// <summary>True when a piece of a fill would come back on a road that a Side has planned.</summary>
    private bool IsPlannedForRoad(NavFootprint ground) => HasFills && _roads is RoadNetwork roads
        && RoadGround.CellsUnder(BuildGrid, ground).Any(cell => _sides.Any(side => roads.PlansOf(side).ContainsKey(cell)));
}
