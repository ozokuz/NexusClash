using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Glades;
using NexusClash.Simulation.Glades.Ruins;
using NexusClash.Simulation.Economy;
using NexusClash.Simulation.Fog;
using NexusClash.Simulation.Goods;
using NexusClash.Simulation.MapGeneration;
using NexusClash.Simulation.Matches;
using NexusClash.Simulation.Navigation;
using NexusClash.Simulation.Power;
using NexusClash.Simulation.Roads;
using NexusClash.Simulation.Views;
using NexusClash.Simulation.Weather;

namespace NexusClash.Simulation.Buildings;

/// <summary>
/// The placement check a viewer can run from its <see cref="MatchView"/> alone, for the preview
/// under the cursor where no match runs (a LAN Guest). It checks what the view knows as the match's
/// <see cref="Match.CheckPlacement(SideId, DefinitionId, BuildPlacement)"/> does, in the same order:
/// the Side's Faction, building limit, the Build grid and the Map outline, Ramps
/// and level ground, sight (the Team fog's Visible cells), the Units, buildings and Deposits in
/// the view, the Map's Obstacles, stakes and Claims, then the Side's Goods. The match answers the same from the same
/// knowledge; only the order itself also checks what the view hides on the footprint and the navmesh,
/// and whether the Team's Idle Units there find free places to step off to (#54), which needs the
/// navmesh: the preview lists them in <see cref="PlacementCheck.UnitsToMove"/> as the match does,
/// and a LAN Guest then asks the Host's match (<see cref="Net.PlacementQuery"/>).
/// </summary>
public static class PlacementPreview
{
    /// <summary>How much two footprints may share along an edge and still stand flush: float slack, far below a cell.</summary>
    private const float FlushTolerance = 0.01f;

    /// <summary>Whether the view's Side could place <paramref name="definition"/> at <paramref name="placement"/>, as far as <paramref name="view"/> tells.</summary>
    /// <param name="ways">What it knows of the ways to sites in a wood, kept by whoever asks often; null to work that out for this answer alone.</param>
    public static PlacementCheck Check(
        MatchView view, MatchDefinitions definitions, MatchStartSettings settings, SideId side, DefinitionId definition, BuildPlacement placement,
        PlacementPurpose purpose = PlacementPurpose.Site, SiteWays? ways = null)
    {
        System.ArgumentNullException.ThrowIfNull(view);
        System.ArgumentNullException.ThrowIfNull(definitions);
        System.ArgumentNullException.ThrowIfNull(settings);
        if (!definitions.HasBuilding(definition))
        {
            return new PlacementCheck(PlacementRejection.InvalidBuildingType, Vector3.Zero, placement);
        }

        BuildingRecord record = definitions.GetBuilding(definition);
        var grid = BuildGrid.For(settings);
        Vector3 position = grid.CenterOf(record, placement);
        if (settings.Map?.Terrain is MapTerrain terrain)
        {
            position = terrain.OnGround(position);
        }

        if (record.Buildable && purpose is not (PlacementPurpose.Move or PlacementPurpose.Carry) && view.SideOf(side) is SideView own
            && definitions.RightsOf(own.Faction, settings.Mode) is var rights && rights.Of(definition, view.ProgressAt(own, rights, position), isBuilding: true) is { IsAllowed: false } locked)
        {
            return new PlacementCheck(RejectionOf(locked), position, placement);
        }

        if (record.Buildable && definitions.ModeOrDefault(settings.Mode).Events?.Peoples?.IsForNobody(definition, view.Peoples.Select(people => people.People)) == true)
        {
            return new PlacementCheck(PlacementRejection.NeedsPeople, position, placement);
        }

        List<EntityId> moving = new();
        PlacementRejection rejection = Reject(view, definitions, settings, side, record, grid, placement, position, moving, purpose, ways: ways);
        return new PlacementCheck(rejection, position, placement)
        {
            UnitsToMove = rejection is PlacementRejection.None or PlacementRejection.InsufficientResources ? [.. moving] : [],
            IsInRing = IsInRing(view, position, BuildGrid.FootprintOf(record, placement.Rotation)) || IsDoomed(view, definitions, settings, position, BuildGrid.FootprintOf(record, placement.Rotation)),
        };
    }

    private static bool IsInRing(MatchView view, Vector3 position, Vector2 footprint) =>
        view.ComingDeposits.Any(coming => FootprintsOverlap(position, footprint.X * 0.5f, footprint.Y * 0.5f, coming.Place, coming.Footprint));

    /// <summary>True on ground that burns when it closes next (<see cref="BurnRecord"/>).</summary>
    private static bool IsDoomed(MatchView view, MatchDefinitions definitions, MatchStartSettings settings, Vector3 position, Vector2 footprint) =>
        view.Ground is GroundView ground && definitions.WorldOf(settings).TimedGround?.Burn != null && settings.Map?.Terrain.IsAreaClosed(position, footprint.X * 0.5f, footprint.Y * 0.5f, ground.NextClosed) == true;

    /// <summary>What a placement that <paramref name="permission"/> doesn't allow is refused with.</summary>
    public static PlacementRejection RejectionOf(Permission permission) => permission.Lock switch
    {
        LockReason.None => PlacementRejection.None,
        LockReason.NeedsTier => PlacementRejection.NeedsTier,
        LockReason.NeedsTechnology => PlacementRejection.NeedsTechnology,
        LockReason.NeedsGlade => PlacementRejection.NeedsGladeLesson,
        LockReason.NeedsPeople => PlacementRejection.NeedsPeople,
        _ => PlacementRejection.NotInFaction,
    };

    /// <summary>
    /// <see cref="Check(MatchView, MatchDefinitions, MatchStartSettings, SideId, DefinitionId, BuildPlacement, PlacementPurpose, SiteWays)"/>
    /// at the placement turned by <paramref name="rotation"/> whose footprint centre is nearest <paramref name="near"/>.
    /// </summary>
    public static PlacementCheck Check(
        MatchView view, MatchDefinitions definitions, MatchStartSettings settings, SideId side, DefinitionId definition, Vector3 near,
        BuildRotation rotation = BuildRotation.Deg0, PlacementPurpose purpose = PlacementPurpose.Site, SiteWays? ways = null)
    {
        System.ArgumentNullException.ThrowIfNull(definitions);
        System.ArgumentNullException.ThrowIfNull(settings);
        if (!definitions.HasBuilding(definition))
        {
            return new PlacementCheck(PlacementRejection.InvalidBuildingType, new Vector3(near.X, 0f, near.Z), default);
        }

        BuildPlacement placement = BuildGrid.For(settings).Near(definitions.GetBuilding(definition), near, rotation);
        return Check(view, definitions, settings, side, definition, placement, purpose, ways);
    }

    /// <summary>
    /// Whether cell (<paramref name="x"/>, <paramref name="z"/>) could take part of a building of
    /// <paramref name="side"/>'s, as far as <paramref name="view"/> tells, as the match's
    /// <see cref="Match.CheckCell"/> answers for a part of <paramref name="building"/>.
    /// </summary>
    public static PlacementRejection CheckCell(MatchView view, MatchDefinitions definitions, MatchStartSettings settings, SideId side, int x, int z, DefinitionId? building = null, SiteWays? ways = null)
    {
        System.ArgumentNullException.ThrowIfNull(view);
        System.ArgumentNullException.ThrowIfNull(definitions);
        System.ArgumentNullException.ThrowIfNull(settings);
        var grid = BuildGrid.For(settings);
        BuildPlacement cell = new(x, z);
        Vector3 position = grid.CenterOf(BuildGrid.CellProbe, cell);
        if (settings.Map?.Terrain is MapTerrain terrain)
        {
            position = terrain.OnGround(position);
        }

        return Reject(view, definitions, settings, side, BuildGrid.CellProbe, grid, cell, position, null, PlacementPurpose.Cell, building, ways);
    }

    /// <summary>Why no <paramref name="building"/> can stand here because of the Glades in the view.</summary>
    private static PlacementRejection CheckGlades(MatchView view, MatchDefinitions definitions, MatchStartSettings settings, BuildGrid grid, SideId side, DefinitionId building, Vector3 center, float halfX, float halfZ)
    {
        if (view.Glades is not GladesView glades || definitions.ModeOrDefault(settings.Mode).Glades is not GladesRecord rules)
        {
            return PlacementRejection.None;
        }

        bool isCamp = rules.Camp?.Building == building;
        var rebuilt = definitions.GetBuilding(building).Ruin as Rebuilt;
        foreach (GladeView glade in glades.All)
        {
            if (!FootprintsOverlap(center, halfX, halfZ, glade.Position, glade.Size))
            {
                continue;
            }

            NavFootprint? centre = glade.Content is { HasCentre: true } content && rules.Get(content.Id) is { WidthCells: > 0, DepthCells: > 0 } inside
                ? GladeSites.CentreOf(grid, glade.Position, inside.WidthCells, inside.DepthCells)
                : null;
            if (GladeSites.Check(glade.Screen(), isCamp, glade.IsOpen && glade.Content?.IsOver != true, glade.Camps.Any(camp => camp.Side == side), centre, center, halfX, halfZ,
                rebuilt == null ? null : CanWakeIn(view, definitions, rules, side, glade, rebuilt)) is PlacementRejection answer)
            {
                return answer;
            }
        }

        return isCamp ? PlacementRejection.NeedsOpenGlade : rebuilt != null ? PlacementRejection.NeedsEmptiedGlade : PlacementRejection.None;
    }

    private static bool CanWakeIn(MatchView view, MatchDefinitions definitions, GladesRecord rules, SideId side, GladeView glade, Rebuilt rebuilt) => glade.IsOpen && glade.Danger == rebuilt.Danger
        && glade.Content is { } inside && (inside.IsOver || GladeSites.IsLeftTo(side, inside.Answers, rules.Get(inside.Id)))
        && !view.Buildings.Any(building => definitions.GetBuilding(building.Definition).Ruin is Rebuilt && FootprintsOverlap(building.Position, 0f, 0f, glade.Position, glade.Size));

    /// <summary>
    /// True when a footprint of half-extents <paramref name="halfX"/> by <paramref name="halfZ"/> at
    /// <paramref name="center"/> shares ground with one of <paramref name="otherFootprint"/> at
    /// <paramref name="otherCenter"/>. Footprints that only touch along an edge stand flush and don't.
    /// </summary>
    internal static bool FootprintsOverlap(Vector3 center, float halfX, float halfZ, Vector3 otherCenter, Vector2 otherFootprint) =>
        SimMath.Abs(center.X - otherCenter.X) < halfX + otherFootprint.X * 0.5f - FlushTolerance
        && SimMath.Abs(center.Z - otherCenter.Z) < halfZ + otherFootprint.Y * 0.5f - FlushTolerance;

    /// <summary>The placement checks; the Team's Idle Units on the footprint or its ring go into <paramref name="moving"/> when given.</summary>
    private static PlacementRejection Reject(
        MatchView view, MatchDefinitions definitions, MatchStartSettings settings, SideId side, BuildingRecord record, BuildGrid grid,
        BuildPlacement placement, Vector3 position, List<EntityId>? moving, PlacementPurpose purpose, DefinitionId? partOf = null, SiteWays? ways = null)
    {
        GeneratedMap? begun = settings.Map;
        settings = settings.Without(view.GoneRocks);
        if (!record.Buildable)
        {
            return PlacementRejection.InvalidBuildingType;
        }

        bool isMove = purpose is PlacementPurpose.Move or PlacementPurpose.Carry;
        if (!isMove && record.MaxPerSide > 0 && CountOwn(view, side, record.Id) >= record.MaxPerSide)
        {
            return PlacementRejection.BuildingLimitReached;
        }

        if (!isMove && record.MaxEmpty > 0 && CountOwn(view, side, record.Id, building => building.StoreFor(StoreRole.Heap) is { Held.Count: 0 }) >= record.MaxEmpty)
        {
            return PlacementRejection.HeapsLieEmpty;
        }

        if (!isMove && CheckHeroBuilding(view, definitions, settings, side, record) is var hero and not PlacementRejection.None)
        {
            return hero;
        }

        if (!grid.Contains(record, placement))
        {
            return PlacementRejection.OutOfBounds;
        }

        MatchRulesRecord rules = definitions.Rules;
        Vector2 footprint = BuildGrid.FootprintOf(record, placement.Rotation);
        float halfX = footprint.X * 0.5f;
        float halfZ = footprint.Y * 0.5f;
        MapTerrain? terrain = settings.Map?.Terrain;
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
            if (terrain.IsNearRamp(position, halfX, halfZ, settings.RampBuildClearance))
            {
                return PlacementRejection.NearRamp;
            }

            if ((record.Power is not { StandsOnCliffs: true } && !terrain.IsLevelArea(position, halfX, halfZ)) || terrain.TouchesWater(position, halfX, halfZ))
            {
                return PlacementRejection.UnbuildableGround;
            }

            if (terrain.IsAreaClosed(position, halfX, halfZ, definitions.WorldOf(settings).TimedGround is TimedGroundRecord timed ? timed.NoBuilding | (timed.Burn != null ? view.Ground?.Closed ?? 0 : 0) : 0))
            {
                return PlacementRejection.GroundClosed;
            }

            if (record.IsHq && terrain.IsAreaClosed(position, halfX, halfZ, definitions.WorldOf(settings).TimedGround?.CanFall ?? 0))
            {
                return PlacementRejection.HqNeedsFirmGround;
            }

            if (terrain.IsAreaClosed(position, halfX, halfZ, view.Ground?.Leaning ?? 0))
            {
                return PlacementRejection.IslandLeans;
            }
        }

        if (record.KnowHow?.Link?.Foot is DefinitionId foot && CheckFoot(view, definitions, settings, side, definitions.GetBuilding(foot), grid, placement, position, footprint, purpose, ways) is not PlacementRejection.None and var below)
        {
            return below;
        }

        if (purpose == PlacementPurpose.Carry ? !IsExplored(view, settings, position) : !IsFootprintVisible(view, settings, position, halfX, halfZ))
        {
            return PlacementRejection.InFogOfWar;
        }

        bool isRoof = Match.IsRoof(partOf is DefinitionId whole ? definitions.GetBuilding(whole) : record);
        foreach (UnitView unit in purpose == PlacementPurpose.Stake || isMove || isRoof ? [] : view.Units)
        {
            float r = definitions.GetUnit(unit.Definition).Radius + rules.PlacementUnitClearancePadding;
            float dx = unit.Position.X - SimMath.Clamp(unit.Position.X, position.X - halfX, position.X + halfX);
            float dz = unit.Position.Z - SimMath.Clamp(unit.Position.Z, position.Z - halfZ, position.Z + halfZ);
            if ((dx * dx) + (dz * dz) > r * r)
            {
                continue;
            }

            // Only the Team's Units carry a Detail: an Idle one steps off, as an animal does for anybody, and anything else blocks.
            bool isAnimal = unit.Side == SideId.Neutral && definitions.WorldOf(settings).FindAnimal(unit.Definition) != null;
            if (!isAnimal && (unit.Detail is not { IsIdle: true } || view.SideOf(unit.Side)?.Team != view.SideOf(side)?.Team))
            {
                return PlacementRejection.BlockedByUnit;
            }

            moving?.Add(unit.Id);
        }

        if (view.Market is MarketView market
            && (market.Exchange?.Overlaps(position, halfX, halfZ) == true || market.Landings.Any(landing => landing.Overlaps(position, halfX, halfZ))))
        {
            return PlacementRejection.BlockedByBuilding;
        }

        if (view.Events is MapEventsView events
            && (events.Grounds.Any(ground => FootprintsOverlap(position, halfX, halfZ, ground.Position, ground.Size)) || events.Story?.Plots.Any(plot => FootprintsOverlap(position, halfX, halfZ, plot.Center, plot.Size)) == true))
        {
            return PlacementRejection.BlockedByBuilding;
        }

        if (CheckGlades(view, definitions, settings, grid, side, partOf ?? record.Id, position, halfX, halfZ) is var inGlade and not PlacementRejection.None)
        {
            return inGlade;
        }

        foreach (BuildingView building in view.Buildings)
        {
            if (Match.IsRoof(definitions.GetBuilding(building.Definition)) == isRoof && FootprintsOverlap(position, halfX, halfZ, building.Position, building.Footprint))
            {
                return PlacementRejection.BlockedByBuilding;
            }
        }

        if (!isRoof && view.Roads is RoadsView roads
            && RoadGround.CellsUnder(grid, new NavFootprint(position, footprint)).Any(cell => new RoadCell(roads.Codes[cell]).Kind == RoadKind.RailBed))
        {
            return PlacementRejection.OnRailBed;
        }

        bool isCleared = Match.IsClearedFor(definitions.WorldOf(settings), partOf is DefinitionId part ? definitions.GetBuilding(part) : record, purpose);
        foreach (DepositView deposit in isRoof ? [] : view.Deposits)
        {
            if (!deposit.IsDepleted && !(isCleared && deposit.CanBeCleared)
                && DepositSites.Check(
                    definitions, partOf ?? record.Id, partOf != null, new NavFootprint(position, footprint), deposit.PlaceGood, new NavFootprint(deposit.Position, deposit.Footprint), rules.PlacementDepositClearancePadding)
                    is var onDeposit and not PlacementRejection.None)
            {
                return onDeposit;
            }
        }

        if (record.KnowHow?.Pit != null && DepositSites.RecipeAt(view, definitions, settings, record.Id, position, placement) == null)
        {
            return PlacementRejection.NeedsUsedUpDeposit;
        }

        if (record.Power?.Drive is { Spots.Count: > 0 } drive && DriveSpots.At(
            drive, terrain, new NavFootprint(position, footprint),
            view.Deposits.Where(deposit => !deposit.IsDepleted).Select(deposit => (deposit.PlaceGood, new NavFootprint(deposit.Position, deposit.Footprint)))) == DriveSpot.None)
        {
            return PlacementRejection.NeedsDriveSpot;
        }

        if (record.NeedsHighGround && terrain is { MaxLevel: > 0 } && terrain.LevelAt(position) == 0)
        {
            return PlacementRejection.NeedsHighGround;
        }

        if (settings.Map != null)
        {
            float reachX = halfX + clearance;
            float reachZ = halfZ + clearance;
            foreach (GeneratedObstacle obstacle in settings.Map.Obstacles)
            {
                if (Overlaps(new NavFootprint(obstacle.GroundCenter, new Vector2(obstacle.Size.X, obstacle.Size.Z)), position, reachX, reachZ))
                {
                    return PlacementRejection.BlockedByObstacle;
                }
            }
        }

        if (charge != null && Rocks.At(charge, begun, view.GoneRocks, position, footprint) == null)
        {
            return PlacementRejection.NeedsRock;
        }

        if (record.KnowHow?.Link?.Kind == LinkKind.Pipe && !view.Buildings.Any(host => host.Side == side && host.IsUnderConstruction != true && host.Stores.Count > 0
            && definitions.GetBuilding(host.Definition).KnowHow?.Link == null && PipeSites.AreFlush(position, footprint, host.Position, host.Footprint)))
        {
            return PlacementRejection.NeedsHost;
        }

        if (!OpenGround.Suits(
            record, definitions.ModeOrDefault(settings.Mode).Weather, terrain, position,
            view.Deposits.Where(deposit => !deposit.IsDepleted).Select(deposit => (definitions.DepositHeightOf(deposit.Good, definitions.WorldOf(settings).FindFill(deposit.Fill)), deposit.Position))))
        {
            return PlacementRejection.NeedsOpenGround;
        }

        EnvironmentRecord world = definitions.WorldOf(settings);
        if (KeptGround.NeededBy(record.Id, world) is DefinitionId ground && !KeptGround.IsOn(ground, position, view.Deposits.Where(deposit => !deposit.IsDepleted)
            .Select(deposit => (definitions.DepositCoversOf(deposit.Good, world.FindFill(deposit.Fill)), deposit.Position, deposit.Footprint))
            .Concat(view.Buildings.Where(giver => giver.IsUnderConstruction != true && view.SideOf(giver.Side)?.Team == view.SideOf(side)?.Team)
                .Select(giver => (definitions.GetBuilding(giver.Definition).Covers, giver.Position, giver.Footprint)))))
        {
            return PlacementRejection.NeedsItsGround;
        }

        if (isMove && IsInRing(view, position, footprint))
        {
            return PlacementRejection.RingThere;
        }

        PlacementRejection land = LandPreview.Check(view, definitions, settings, side, record, new NavFootprint(position, footprint), purpose);
        if (land != PlacementRejection.None)
        {
            return land;
        }

        if (isCleared && CheckWay(view, definitions, settings with { Map = begun }, side, new NavFootprint(position, footprint), purpose, ways ?? new SiteWays()) is var way and not PlacementRejection.None)
        {
            return way;
        }

        GoodAmounts goods = view.SideOf(side)?.Goods ?? default;
        if (purpose == PlacementPurpose.Stake || isMove)
        {
            return PlacementRejection.None;
        }

        bool isPaidAtOnce = definitions.ModeOrDefault(settings.Mode).Stores == null;
        return isPaidAtOnce && !goods.Covers(BuildBill.AsSeen(view, definitions, settings.Mode, side, record)) ? PlacementRejection.InsufficientResources
            : record.Credits > 0 && !(view.SideOf(side)?.Books is SideBooksView books && Credits.Of(record.Credits) <= books.Credits + books.DebtLimit) ? PlacementRejection.NotEnoughCredits
            : PlacementRejection.None;
    }

    /// <summary>As the match answers: free level ground below the Cliff for the <paramref name="foot"/> of a hoist.</summary>
    private static PlacementRejection CheckFoot(
        MatchView view, MatchDefinitions definitions, MatchStartSettings settings, SideId side, BuildingRecord foot, BuildGrid grid, BuildPlacement placement, Vector3 position, Vector2 footprint, PlacementPurpose purpose, SiteWays? ways)
    {
        MapTerrain? terrain = settings.Map?.Terrain;
        if (HoistSites.FootOf(foot, position, footprint, placement.Rotation, terrain, grid) is not BuildPlacement place)
        {
            return PlacementRejection.NeedsCliff;
        }

        List<EntityId> inTheWay = [];
        PlacementRejection rejection = Reject(view, definitions, settings, side, foot with { Buildable = true }, grid, place, terrain!.OnGround(grid.CenterOf(foot, place)), inTheWay, purpose, ways: ways);
        return rejection == PlacementRejection.None && inTheWay.Count > 0 ? PlacementRejection.BlockedByUnit : rejection;
    }

    /// <summary>As the match answers: one Hero building per Side, and only the living Hero's, once the Match mode has them.</summary>
    private static PlacementRejection CheckHeroBuilding(MatchView view, MatchDefinitions definitions, MatchStartSettings settings, SideId side, BuildingRecord record)
    {
        if (record.HeroHome is not HeroHomeRecord home)
        {
            return PlacementRejection.None;
        }

        foreach (BuildingView building in view.Buildings)
        {
            if (building.Side == side && definitions.GetBuilding(building.Definition).HeroHome != null)
            {
                return PlacementRejection.BuildingLimitReached;
            }
        }

        if (view.SideOf(side)?.Hero?.Definition is DefinitionId alive && alive != home.Hero)
        {
            return PlacementRejection.OtherHeroAlive;
        }

        return definitions.ModeOrDefault(settings.Mode).Economy?.Heroes?.IsTooEarly(view.Tick) == true ? PlacementRejection.TooEarlyForHero : PlacementRejection.None;
    }

    /// <summary>As the match answers: somebody of <paramref name="side"/> can get to a site on <paramref name="ground"/>, or cut a way there, where known pieces have to go for it.</summary>
    private static PlacementRejection CheckWay(MatchView view, MatchDefinitions definitions, MatchStartSettings settings, SideId side, NavFootprint ground, PlacementPurpose purpose, SiteWays ways) =>
        ways.WayTo(view, definitions, settings, side, ground) is { } way && (way.Count == 0 || purpose != PlacementPurpose.Stake) ? PlacementRejection.None : PlacementRejection.NoWayThere;

    private static int CountOwn(MatchView view, SideId side, DefinitionId definition, Func<BuildingView, bool>? which = null)
    {
        int count = 0;
        foreach (BuildingView building in view.Buildings)
        {
            if (building.Side == side && building.Definition == definition && which?.Invoke(building) != false)
            {
                count++;
            }
        }

        return count;
    }

    /// <summary>True when the view's Team fog shows the footprint's centre and four inset corners Visible (all of it without fog).</summary>
    private static bool IsFootprintVisible(MatchView view, MatchStartSettings settings, Vector3 center, float halfX, float halfZ)
    {
        if (view.Fog is not TeamFog fog)
        {
            return true;
        }

        (int width, int height, Vector2 origin) = FogOfWar.GridFor(settings.Map?.Size ?? settings.MapSize);
        float insetX = SimMath.Max(0.1f, halfX - 0.15f);
        float insetZ = SimMath.Max(0.1f, halfZ - 0.15f);
        return IsVisible(fog, width, height, origin, center)
            && IsVisible(fog, width, height, origin, center + new Vector3(insetX, 0f, insetZ))
            && IsVisible(fog, width, height, origin, center + new Vector3(-insetX, 0f, insetZ))
            && IsVisible(fog, width, height, origin, center + new Vector3(insetX, 0f, -insetZ))
            && IsVisible(fog, width, height, origin, center + new Vector3(-insetX, 0f, -insetZ));
    }

    private static bool IsExplored(MatchView view, MatchStartSettings settings, Vector3 point)
    {
        (int width, int height, Vector2 origin) = FogOfWar.GridFor(settings.Map?.Size ?? settings.MapSize);
        return view.Fog is not TeamFog fog || StateAt(fog, width, height, origin, point) != VisibilityState.Unexplored;
    }

    private static bool IsVisible(TeamFog fog, int width, int height, Vector2 origin, Vector3 point) => StateAt(fog, width, height, origin, point) == VisibilityState.Visible;

    private static VisibilityState StateAt(TeamFog fog, int width, int height, Vector2 origin, Vector3 point)
    {
        int x = (int)SimMath.Floor((point.X - origin.X) / FogOfWar.CellSize);
        int z = (int)SimMath.Floor((point.Z - origin.Y) / FogOfWar.CellSize);
        return x >= 0 && x < width && z >= 0 && z < height ? fog.Cells[(z * width) + x] : VisibilityState.Unexplored;
    }

    internal static bool Overlaps(NavFootprint obstacle, Vector3 center, float reachX, float reachZ)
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
}
