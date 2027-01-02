using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using NexusClash.Simulation.Buildings;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Economy;
using NexusClash.Simulation.Fog;
using NexusClash.Simulation.Goods;
using NexusClash.Simulation.MapGeneration;
using NexusClash.Simulation.Navigation;
using NexusClash.Simulation.Orders;
using NexusClash.Simulation.Power;
using NexusClash.Simulation.Weather;

namespace NexusClash.Simulation.Matches;

/// <summary>
/// Building placement: the side-effect-free check the placement preview runs every frame. The
/// place-building order (<see cref="PlaceBuilding"/>) starts a Construction site when it accepts.
/// </summary>
public sealed partial class Match
{
    /// <summary>
    /// Whether <paramref name="side"/> could place <paramref name="definition"/> at
    /// <paramref name="placement"/> on the Build grid now, as far as its Team knows, without changing
    /// anything. Checks in order: what the Side's Faction and Tier allow, building limit, the grid and the Map outline, Ramps and level
    /// ground, sight, Units, buildings, Rail-bed and Deposits the Side sees or remembers, the Map's static
    /// obstacles, stakes and Claims, a way to a site whose ground has to be cleared, room for the Units that step off, then Goods where a site is paid for at once. Buildings may stand flush: only
    /// overlapping cells block. The Team's Idle Units on the footprint or its clearance ring don't
    /// block (#54): they are <see cref="PlacementCheck.UnitsToMove"/>, refused as blocking only when
    /// one has no free place to step off to. Every answer but that room can be worked out from the
    /// Side's own MatchView (<see cref="PlacementPreview"/>), so it never depends on what the fog
    /// hides; the order itself is also refused when something hidden stands on the footprint
    /// (<see cref="CheckPhysicalRoom"/>).
    /// </summary>
    public PlacementCheck CheckPlacement(SideId side, DefinitionId definition, BuildPlacement placement) =>
        CheckPlacement(side, definition, placement, PlacementPurpose.Site);

    /// <summary>The same for whatever <paramref name="purpose"/> the ground is wanted for.</summary>
    public PlacementCheck CheckPlacement(SideId side, DefinitionId definition, BuildPlacement placement, PlacementPurpose purpose)
    {
        if (!Definitions.HasBuilding(definition))
        {
            return new PlacementCheck(PlacementRejection.InvalidBuildingType, Vector3.Zero, placement);
        }

        BuildingRecord record = Definitions.GetBuilding(definition);
        Vector3 position = GroundCenterOf(record, placement);
        if (record.Buildable && purpose is not (PlacementPurpose.Move or PlacementPurpose.Carry) && MayMake(side, definition, isBuilding: true, position) is { IsAllowed: false } locked)
        {
            return new PlacementCheck(PlacementPreview.RejectionOf(locked), position, placement);
        }

        PlacementRejection rejection = Reject(side, record, placement, position, purpose);
        ValueList<EntityId> moving = rejection is PlacementRejection.None or PlacementRejection.InsufficientResources
            ? [.. _stepOffs.Select(stepOff => stepOff.Unit.Id)]
            : [];
        Vector2 ground = BuildGrid.FootprintOf(record, placement.Rotation);
        return new PlacementCheck(rejection, position, placement) { UnitsToMove = moving, IsInRing = IsInKnownRing(side, position, ground.X * 0.5f, ground.Y * 0.5f) || IsGroundDoomed(position, ground.X * 0.5f, ground.Y * 0.5f) };
    }

    /// <summary>
    /// <see cref="CheckPlacement(SideId, DefinitionId, BuildPlacement)"/> at the placement turned by
    /// <paramref name="rotation"/> whose footprint centre is nearest <paramref name="near"/>: what a
    /// cursor or a search over world points asks.
    /// </summary>
    public PlacementCheck CheckPlacement(SideId side, DefinitionId definition, Vector3 near, BuildRotation rotation = BuildRotation.Deg0)
    {
        if (!Definitions.HasBuilding(definition))
        {
            return new PlacementCheck(PlacementRejection.InvalidBuildingType, new Vector3(near.X, 0f, near.Z), default);
        }

        return CheckPlacement(side, definition, BuildGrid.Near(Definitions.GetBuilding(definition), near, rotation));
    }

    /// <summary>
    /// Whether cell (<paramref name="x"/>, <paramref name="z"/>) of the Build grid could take part of
    /// a building of <paramref name="side"/>'s now, as far as its Team knows: the placement checks
    /// for that one cell, without a building limit or a cost. For the placement overlay's tint: the
    /// Team's Idle Units on it don't block, and whether they would find room to step off isn't asked.
    /// A Deposit that <paramref name="building"/> may stand on doesn't block either.
    /// </summary>
    public PlacementRejection CheckCell(SideId side, int x, int z, DefinitionId? building = null)
    {
        BuildPlacement cell = new(x, z);
        return Reject(side, BuildGrid.CellProbe, cell, GroundCenterOf(BuildGrid.CellProbe, cell), PlacementPurpose.Cell, building);
    }

    /// <summary>The centre of <paramref name="record"/>'s footprint at <paramref name="placement"/>, on the ground.</summary>
    private Vector3 GroundCenterOf(BuildingRecord record, BuildPlacement placement)
    {
        Vector3 center = BuildGrid.CenterOf(record, placement);
        return Map?.Terrain is MapTerrain terrain ? terrain.OnGround(center) : center;
    }

    /// <summary>
    /// The placement checks; for a <see cref="PlacementPurpose.Site"/>, the places the Units that step off
    /// go to are left in <see cref="_stepOffs"/> when the answer is none or the cost.
    /// </summary>
    private PlacementRejection Reject(SideId side, BuildingRecord record, BuildPlacement placement, Vector3 position, PlacementPurpose purpose, DefinitionId? partOf = null)
    {
        _stepOffs.Clear();
        if (!record.Buildable)
        {
            return PlacementRejection.InvalidBuildingType;
        }

        bool isMove = purpose is PlacementPurpose.Move or PlacementPurpose.Carry;
        if (!isMove && record.MaxPerSide > 0 && CountLive(side, record.Id) >= record.MaxPerSide)
        {
            return PlacementRejection.BuildingLimitReached;
        }

        if (!isMove && record.MaxEmpty > 0 && CountEmptyHeaps(side, record.Id) >= record.MaxEmpty)
        {
            return PlacementRejection.HeapsLieEmpty;
        }

        PlacementRejection heroBuilding = isMove ? PlacementRejection.None : CheckHeroBuilding(side, record);
        if (heroBuilding != PlacementRejection.None)
        {
            return heroBuilding;
        }

        if (!BuildGrid.Contains(record, placement))
        {
            return PlacementRejection.OutOfBounds;
        }

        MatchRulesRecord rules = Definitions.Rules;
        Vector2 footprint = BuildGrid.FootprintOf(record, placement.Rotation);
        float halfX = footprint.X * 0.5f;
        float halfZ = footprint.Y * 0.5f;
        MapTerrain? terrain = Map?.Terrain;
        RockChargeRecord? charge = record.KnowHow?.RockCharge;
        // A charge lies right against its rock.
        float margin = charge != null ? 0f : rules.PlacementBoundsMargin;
        float clearance = charge != null ? 0f : rules.PlacementObstacleClearancePadding;
        if (terrain != null && !terrain.IsAreaWalkable(position, halfX + margin, halfZ + margin))
        {
            return PlacementRejection.OutOfBounds;
        }

        if (terrain != null)
        {
            if (terrain.IsNearRamp(position, halfX, halfZ, Settings.RampBuildClearance))
            {
                return PlacementRejection.NearRamp;
            }

            if ((record.Power is not { StandsOnCliffs: true } && !terrain.IsLevelArea(position, halfX, halfZ)) || IsOnWater(position, halfX, halfZ))
            {
                return PlacementRejection.UnbuildableGround;
            }

            if (terrain.IsAreaClosed(position, halfX, halfZ, (Environment.TimedGround?.NoBuilding ?? 0) | (GroundBurn != null ? _closedGround : 0)))
            {
                return PlacementRejection.GroundClosed;
            }

            if (record.IsHq && terrain.IsAreaClosed(position, halfX, halfZ, Environment.TimedGround?.CanFall ?? 0))
            {
                return PlacementRejection.HqNeedsFirmGround;
            }

            if (terrain.IsAreaClosed(position, halfX, halfZ, LeaningIslands))
            {
                return PlacementRejection.IslandLeans;
            }
        }

        if (record.KnowHow?.Link?.Foot is DefinitionId foot && CheckFoot(side, Definitions.GetBuilding(foot), placement, position, footprint, purpose) is not PlacementRejection.None and var below)
        {
            return below;
        }

        // Sight before anything that could reveal what the fog hides.
        if (purpose == PlacementPurpose.Carry ? !IsExplored(side, position) : !Fog.IsFootprintVisible(side, position, halfX, halfZ))
        {
            return PlacementRejection.InFogOfWar;
        }

        bool isRoof = IsRoof(partOf is DefinitionId whole ? Definitions.GetBuilding(whole) : record);

        // Only what the Side sees or knows of blocks by name: the clearance rings reach past the
        // footprint, and naming a hidden blocker there would reveal it.
        SiteArea area = new(position, halfX, halfZ, rules.PlacementUnitClearancePadding);
        if (purpose != PlacementPurpose.Stake && !isMove && !isRoof && !SortUnitsOnSite(side, area))
        {
            return PlacementRejection.BlockedByUnit;
        }

        PlacementRejection glade = CheckGlades(side, partOf ?? record.Id, position, halfX, halfZ);
        if (glade != PlacementRejection.None)
        {
            return glade;
        }

        if (OverlapsBuilding(position, halfX, halfZ, id => Fog.HasDiscovered(side, id), isRoof)
            || OverlapsRememberedBuilding(side, position, halfX, halfZ, isRoof))
        {
            return PlacementRejection.BlockedByBuilding;
        }

        if (!isRoof && OverlapsRailBed(position, halfX, halfZ))
        {
            return PlacementRejection.OnRailBed;
        }

        bool isCleared = IsClearedFor(Environment, partOf is DefinitionId part ? Definitions.GetBuilding(part) : record, purpose);
        PlacementRejection onDeposit = isRoof ? PlacementRejection.None
            : CheckDeposits(record.Id, partOf, position, footprint, rules.PlacementDepositClearancePadding, deposit => !(isCleared && deposit.CanBeCleared) && KnowsDeposit(side, deposit.Id));
        if (onDeposit != PlacementRejection.None)
        {
            return onDeposit;
        }

        if (record.KnowHow?.Pit != null && !StandsOnUsedUp(side, record.Id, position, footprint))
        {
            return PlacementRejection.NeedsUsedUpDeposit;
        }

        if (record.Power?.Drive is { Spots.Count: > 0 } drive && DriveSpots.At(
            drive, terrain, new NavFootprint(position, footprint),
            KnownDepositsNear(side, position, DriveSpots.ReachOf(drive, footprint.X), DriveSpots.ReachOf(drive, footprint.Y)).Select(deposit => (deposit.PlaceGood, FootprintOf(deposit)))) == DriveSpot.None)
        {
            return PlacementRejection.NeedsDriveSpot;
        }

        if (record.NeedsHighGround && terrain is { MaxLevel: > 0 } && terrain.LevelAt(position) == 0)
        {
            return PlacementRejection.NeedsHighGround;
        }

        if (OverlapsStaticObstacle(position, halfX + clearance, halfZ + clearance))
        {
            return PlacementRejection.BlockedByObstacle;
        }

        if (charge != null && Rocks.At(charge, Settings.Map, _goneRocks, position, footprint) == null)
        {
            return PlacementRejection.NeedsRock;
        }

        if (record.KnowHow?.Link?.Kind == LinkKind.Pipe && HostBeside(side, position, footprint) == null)
        {
            return PlacementRejection.NeedsHost;
        }

        if (!OpenGround.Suits(
            record, Mode.Weather, terrain, position,
            KnownDepositsNear(side, position, Mode.Weather?.VaneOpenRadius ?? 0f, Mode.Weather?.VaneOpenRadius ?? 0f)
                .Select(deposit => (Definitions.DepositHeightOf(deposit.Good, deposit.Fill), deposit.Position))))
        {
            return PlacementRejection.NeedsOpenGround;
        }

        if (KeptGround.NeededBy(record.Id, Environment) is DefinitionId ground && KeptGround.ReachOf(ground, Environment) is float around
            && !KeptGround.IsOn(ground, position, KnownDepositsNear(side, position, around, around).Select(deposit => (Definitions.DepositCoversOf(deposit.Good, deposit.Fill), deposit.Position, deposit.Footprint))
                .Concat(GroundGivers(side))))
        {
            return PlacementRejection.NeedsItsGround;
        }

        if (isMove && IsInKnownRing(side, position, halfX, halfZ))
        {
            return PlacementRejection.RingThere;
        }

        PlacementRejection land = CheckLand(side, record, position, halfX, halfZ, purpose);
        if (land != PlacementRejection.None)
        {
            return land;
        }

        if (isCleared && CheckWay(side, new NavFootprint(position, footprint), purpose) is var way and not PlacementRejection.None)
        {
            return way;
        }

        if (purpose == PlacementPurpose.Site && !isRoof && !TryFindStepOffPlaces(side, area))
        {
            return PlacementRejection.BlockedByUnit;
        }

        if (purpose == PlacementPurpose.Stake || isMove)
        {
            return PlacementRejection.None;
        }

        return !HasSiteBills && !Goods.CanAfford(side, GoodsContext.At(position), BillFor(side, record)) ? PlacementRejection.InsufficientResources
            : CheckPay(side, Credits.Of(record.Credits), record.Cost) != OrderRejection.None ? PlacementRejection.NotEnoughCredits
            : PlacementRejection.None;
    }

    private int CountLive(SideId side, DefinitionId definition)
    {
        int count = 0;
        foreach (BuildingState building in _buildings)
        {
            if (building.Side == side && building.Definition == definition && building.IsAlive)
            {
                count++;
            }
        }

        return count;
    }

    /// <summary>True over the Exchange, a landing, a ground for events or a plot of the Company. Everyone knows where they are.</summary>
    private bool OverlapsPlace(Vector3 center, float halfX, float halfZ) =>
        _exchange?.Overlaps(center, halfX, halfZ) == true || _landings.Exists(landing => landing.Overlaps(center, halfX, halfZ)) || OverlapsEventGround(center, halfX, halfZ) || OverlapsPlot(center, halfX, halfZ);

    /// <summary>The landings, grounds for events and plots of <see cref="OverlapsPlace"/>.</summary>
    private IEnumerable<NavFootprint> PlacesKeptFree() => [.. _landings.Select(landing => landing.Ground), .. EventGroundFootprints(), .. PlotFootprints()];

    /// <summary>True for a building on posts, which shares its ground with everything but another roof.</summary>
    internal static bool IsRoof(BuildingRecord record) => record.KnowHow?.Roof != null;

    /// <summary>True when something that <paramref name="counts"/> is in the way of a footprint: other buildings, or for a roof other roofs.</summary>
    private bool OverlapsBuilding(Vector3 center, float halfX, float halfZ, System.Func<EntityId, bool> counts, bool isRoof = false)
    {
        if (OverlapsPlace(center, halfX, halfZ))
        {
            return true;
        }

        foreach (BuildingState building in _buildings)
        {
            if (building.IsAlive && building.IsSolid != isRoof && counts(building.Id)
                && PlacementPreview.FootprintsOverlap(center, halfX, halfZ, building.Position, building.Footprint))
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>True when a building <paramref name="side"/>'s Team remembers but that is gone from the match overlaps the footprint.</summary>
    private bool OverlapsRememberedBuilding(SideId side, Vector3 center, float halfX, float halfZ, bool isRoof)
    {
        if (!Fog.Enabled)
        {
            return false;
        }

        TeamFog team = Fog.TeamOf(side);
        foreach (EntityId id in team.DiscoveredBuildings)
        {
            if ((!_buildingsById.TryGetValue(id, out BuildingState? live) || !live.IsAlive)
                && team.TryGetRememberedBuilding(id, out RememberedBuilding memory) && IsRoof(Definitions.GetBuilding(memory.Definition)) == isRoof
                && PlacementPreview.FootprintsOverlap(center, halfX, halfZ, memory.Position, memory.Footprint))
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>Whether there is room below the Cliff for the <paramref name="foot"/> of a hoist at <paramref name="position"/>. Units there don't step off for it.</summary>
    private PlacementRejection CheckFoot(SideId side, BuildingRecord foot, BuildPlacement placement, Vector3 position, Vector2 footprint, PlacementPurpose purpose)
    {
        if (HoistSites.FootOf(foot, position, footprint, placement.Rotation, Map?.Terrain, BuildGrid) is not BuildPlacement place)
        {
            return PlacementRejection.NeedsCliff;
        }

        PlacementRejection rejection = Reject(side, foot with { Buildable = true }, place, GroundCenterOf(foot, place), purpose);
        bool isInTheWay = rejection == PlacementRejection.None && _stepOffs.Count > 0;
        _stepOffs.Clear();
        return isInTheWay ? PlacementRejection.BlockedByUnit : rejection;
    }

    /// <summary>
    /// What the place-building order checks after <see cref="CheckPlacement"/> accepts: nothing the
    /// Side doesn't know of stands on the footprint itself and the ground under it is on the navmesh.
    /// Something hidden there is answered as fog, the one reason that names no blocker.
    /// </summary>
    /// <param name="purpose">Pieces of a fill, hidden ones too, are in nobody's way where Workers clear them first (<see cref="IsClearedFor"/>).</param>
    private PlacementRejection CheckPhysicalRoom(BuildingRecord record, BuildPlacement placement, Vector3 position, PlacementPurpose purpose = PlacementPurpose.Move)
    {
        Vector2 footprint = BuildGrid.FootprintOf(record, placement.Rotation);
        float halfX = footprint.X * 0.5f;
        float halfZ = footprint.Y * 0.5f;
        if (IsRoof(record))
        {
            return OverlapsBuilding(position, halfX, halfZ, _ => true, isRoof: true) ? PlacementRejection.InFogOfWar : PlacementRejection.None;
        }

        bool isCleared = IsClearedFor(Environment, record, purpose);
        if (OverlapsBuilding(position, halfX, halfZ, _ => true)
            || CheckDeposits(record.Id, null, position, footprint, 0f, deposit => !(isCleared && deposit.CanBeCleared)) != PlacementRejection.None)
        {
            return PlacementRejection.InFogOfWar;
        }

        if (WaysStayOpen && !KeepsWaysOpen(new NavFootprint(position, footprint)))
        {
            return PlacementRejection.InFogOfWar;
        }

        // Right against a rock only the middle of a charge is ground that Units walk on.
        // What wakes a Ruin takes the place of what stood in the middle of its Glade.
        return record.Ruin is Glades.Ruins.Rebuilt || (record.KnowHow?.RockCharge != null ? IsOnNavMesh(position) : IsBuildableGround(position, halfX, halfZ, isCleared ? BuildGrid.CellSize : 0f)) ? PlacementRejection.None : PlacementRejection.UnbuildableGround;
    }

    /// <summary>True when <paramref name="side"/> sees Deposit <paramref name="deposit"/> or remembers it standing. One it saw empty may have come back since, which it doesn't know.</summary>
    internal bool KnowsDeposit(SideId side, EntityId deposit) =>
        !Fog.Enabled || Fog.TeamOf(side).RemembersStanding(deposit) || Fog.IsDepositVisible(side, deposit);

    /// <summary>Whether <paramref name="side"/> has seen that a <paramref name="deposit"/> is used up.</summary>
    private bool KnowsUsedUp(SideId side, EntityId deposit) =>
        !Fog.Enabled || Fog.TeamOf(side).RemembersGone(deposit) || Fog.IsDepositVisible(side, deposit);

    /// <summary>The Deposits, empty ones too, whose footprint may lie over part of a rectangle <paramref name="halfX"/> and <paramref name="halfZ"/> to each side of <paramref name="center"/>, in entity-id order.</summary>
    private IReadOnlyList<DepositState> DepositsTouching(Vector3 center, float halfX, float halfZ) =>
        _deposits.Touching(center, halfX, halfZ);

    /// <summary>What <paramref name="side"/> knows to stand that near to <paramref name="place"/>, and a few further off, looked for only when somebody goes through it.</summary>
    private IEnumerable<DepositState> KnownDepositsNear(SideId side, Vector3 place, float reachX, float reachZ)
    {
        foreach (DepositState deposit in _deposits.Touching(place, reachX, reachZ))
        {
            if (!deposit.IsDepleted && KnowsDeposit(side, deposit.Id))
            {
                yield return deposit;
            }
        }
    }

    /// <summary>What the Deposits that <paramref name="counts"/> say to a footprint of <paramref name="building"/>, or to one cell of a <paramref name="partOf"/>.</summary>
    private PlacementRejection CheckDeposits(
        DefinitionId building, DefinitionId? partOf, Vector3 center, Vector2 footprint, float padding, System.Func<DepositState, bool> counts)
    {
        foreach (DepositState deposit in DepositsTouching(center, (footprint.X * 0.5f) + padding, (footprint.Y * 0.5f) + padding))
        {
            if ((!deposit.IsDepleted || _leaving.Contains(deposit.Id)) && counts(deposit)
                && DepositSites.Check(
                    Definitions, partOf ?? building, partOf != null, new NavFootprint(center, footprint), deposit.PlaceGood, new NavFootprint(deposit.Position, deposit.Footprint), padding)
                    is var rejection and not PlacementRejection.None)
            {
                return rejection;
            }
        }

        return PlacementRejection.None;
    }

    private bool OverlapsStaticObstacle(Vector3 center, float reachX, float reachZ) => OverlapsObstacleOf(Map, center, reachX, reachZ);

    private static bool OverlapsObstacleOf(GeneratedMap? map, Vector3 center, float reachX, float reachZ)
    {
        if (map != null)
        {
            foreach (GeneratedObstacle obstacle in map.Obstacles)
            {
                if (Overlaps(new NavFootprint(obstacle.GroundCenter, new Vector2(obstacle.Size.X, obstacle.Size.Z)), center, reachX, reachZ))
                {
                    return true;
                }
            }
        }

        return false;
    }

    private static bool Overlaps(NavFootprint obstacle, Vector3 center, float reachX, float reachZ)
    {
        float minX = float.MaxValue;
        float maxX = float.MinValue;
        float minZ = float.MaxValue;
        float maxZ = float.MinValue;
        foreach (Vector2 corner in obstacle.Corners())
        {
            minX = SimMath.Min(minX, corner.X);
            maxX = SimMath.Max(maxX, corner.X);
            minZ = SimMath.Min(minZ, corner.Y);
            maxZ = SimMath.Max(maxZ, corner.Y);
        }

        return center.X + reachX > minX && center.X - reachX < maxX
            && center.Z + reachZ > minZ && center.Z - reachZ < maxZ;
    }

    /// <summary>True when the centre and four inset corners of the footprint lie on the navmesh, or on a Deposit the building may cover.</summary>
    /// <param name="besidePieces">How near to a piece of a fill, in metres, ground does that is too narrow to walk on until that is cleared.</param>
    private bool IsBuildableGround(Vector3 center, float halfX, float halfZ, float besidePieces = 0f)
    {
        float insetX = SimMath.Max(0.1f, halfX - 0.15f);
        float insetZ = SimMath.Max(0.1f, halfZ - 0.15f);
        return IsOnNavMesh(center, besidePieces)
            && IsOnNavMesh(center + new Vector3(insetX, 0f, insetZ), besidePieces)
            && IsOnNavMesh(center + new Vector3(-insetX, 0f, insetZ), besidePieces)
            && IsOnNavMesh(center + new Vector3(insetX, 0f, -insetZ), besidePieces)
            && IsOnNavMesh(center + new Vector3(-insetX, 0f, -insetZ), besidePieces);
    }

    private bool IsOnNavMesh(Vector3 point, float besidePieces = 0f)
    {
        // A Deposit is a hole in the navmesh. The checks before this one refuse every Deposit that may not lie there.
        if (DepositsTouching(point, 0f, 0f).Any(deposit => !deposit.IsDepleted && PlacementPreview.FootprintsOverlap(point, 0f, 0f, deposit.Position, deposit.Footprint)))
        {
            return true;
        }

        if (besidePieces > 0f && PiecesOn(new NavFootprint(point, Vector2.Zero), besidePieces).Count > 0)
        {
            return true;
        }

        if (!Pathfinder.TryFindNearestPoint(point, out Vector3 hit) || SimMath.Abs(hit.Y - point.Y) > 0.75f)
        {
            return false;
        }

        float dx = hit.X - point.X;
        float dz = hit.Z - point.Z;
        return dx * dx + dz * dz <= 0.45f * 0.45f;
    }
}
