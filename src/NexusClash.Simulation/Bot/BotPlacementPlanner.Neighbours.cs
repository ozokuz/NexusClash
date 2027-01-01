using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using NexusClash.Simulation.Buildings;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.MapGeneration;
using NexusClash.Simulation.Matches;

namespace NexusClash.Simulation.Bot;

/// <summary>
/// Sites beside other buildings, for a Faction whose buildings help those they touch (<see cref="NeighboursRecord"/>): the Bot
/// takes the one worth most to all of them, but none that would shut Units in or leave too little room around a building.
/// </summary>
internal sealed partial class BotPlacementPlanner
{
    /// <summary>Sites found to close someone in, while the buildings on the Map are those of <see cref="_closingBuildings"/>.</summary>
    private readonly HashSet<(DefinitionId Building, BuildPlacement Cells)> _closing = new();
    private readonly List<EntityId> _closingBuildings = [];

    /// <summary>What the Side knew of the fill then (<see cref="BotFillGround.Version"/>); null without one.</summary>
    private object? _closingFill;

    /// <summary>The ground around the buildings as they stand, and those buildings and Deposits; made again once they change.</summary>
    private GroundDistanceField? _openGround;
    private readonly List<GroundRect> _solids = [];
    private MapTerrain? _flatGround;

    /// <summary>Places <paramref name="type"/> where it touches others and gives the most; false when its Faction has no such rule or no site is good.</summary>
    private bool TryPlaceBesideOthers(BotWorld w, DefinitionId type, BuildingState ownHq)
    {
        if (w.Roster.Faction.Neighbours is not NeighboursRecord rule || !w.CanAfford(w.BuildingCost(type)))
        {
            return false;
        }

        List<(PlacementCheck Site, float Worth)> sites = [];
        foreach (BuildPlacement cells in TouchingSites(w, type).Distinct())
        {
            PlacementCheck site = w.CheckPlacement(type, cells);
            float meters = site.IsValid ? BotWorld.HorizontalDistance(ownHq.Position, site.Position) : float.PositiveInfinity;
            if (meters <= (NeedsHaulers(w, type) ? w.Match.Stores!.Rules.DepotReach : _nearHqRadii[^1]) && IsShortWalkFromHq(w, ownHq, site.Position, w.Tuning.MaxBuildDetourFactor)
                && !IsSpotThreatenedByVisibleEnemy(w, site.Position, w.Tuning.PlacementThreatRadius))
            {
                sites.Add((site, NeighbourGainAt(w, rule, type, site.Position) - (meters * w.Tuning.NeighbourWalkPenalty)));
            }
        }

        // A stable sort: equal sites keep the order of the buildings they touch.
        return sites.OrderByDescending(site => site.Worth).Take(w.Tuning.NeighbourSitesTried)
            .Any(site => !ClosesAnyoneIn(w, type, site.Site.Placement, site.Site.Position) && w.PlaceBuilding(type, site.Site.Placement).Applied);
    }

    /// <summary>Every unturned site for <paramref name="type"/> that shares a cell edge with a building of the Side.</summary>
    private static List<BuildPlacement> TouchingSites(BotWorld w, DefinitionId type)
    {
        Vector2 footprint = w.Footprint(type);
        List<BuildPlacement> sites = [];
        foreach (BuildingState building in w.Buildings.Where(Counts))
        {
            Vector2 apart = (building.Footprint + footprint) * 0.5f;
            for (float along = 1f - apart.X; along < apart.X; along += BuildGrid.CellSize)
            {
                Add(building, along, -apart.Y);
                Add(building, along, apart.Y);
            }

            for (float along = 1f - apart.Y; along < apart.Y; along += BuildGrid.CellSize)
            {
                Add(building, -apart.X, along);
                Add(building, apart.X, along);
            }
        }

        return sites;

        void Add(BuildingState beside, float x, float z) => sites.Add(w.GridPlacementNear(type, beside.Position + new Vector3(x, 0f, z)));
    }

    /// <summary>What <paramref name="type"/> at <paramref name="position"/> would get from its neighbours and add to theirs, as shares of 1. Construction sites count, as they will stand.</summary>
    private static float NeighbourGainAt(BotWorld w, NeighboursRecord rule, DefinitionId type, Vector3 position)
    {
        Vector2 footprint = w.Footprint(type);
        int count = 0;
        int fitting = 0;
        float given = 0f;
        foreach (BuildingState building in w.Buildings)
        {
            if (!Counts(building) || !BuildGridTouch.Touches(position, footprint, building.Position, building.Footprint))
            {
                continue;
            }

            int fits = rule.Fit(type, building.Definition) ? 1 : 0;
            count++;
            fitting += fits;
            BuildingState[] others = [.. w.Buildings.Where(other => other.Id != building.Id && Counts(other)
                && BuildGridTouch.Touches(building.Position, building.Footprint, other.Position, other.Footprint))];
            int othersFit = others.Count(other => rule.Fit(building.Definition, other.Definition));
            given += rule.BonusOf(others.Length + 1, othersFit + fits) - rule.BonusOf(others.Length, othersFit);
        }

        return rule.BonusOf(count, fitting) + given;
    }

    private static bool Counts(BuildingState building) => building.IsAlive && !building.IsDeconstructing;

    /// <summary>
    /// True when <paramref name="type"/> there would cut off ground Units can walk to now, however little, or leave fewer spots
    /// to walk to around it, or around a building or Deposit beside it, than the tuning asks for. A gap one cell wide counts as shut.
    /// </summary>
    private bool ClosesAnyoneIn(BotWorld w, DefinitionId type, BuildPlacement cells, Vector3 position)
    {
        NoteStandingBuildings(w);
        if (_closing.Contains((type, cells)))
        {
            return true;
        }

        MapTerrain terrain = GroundOf(w);
        int hq = CellUnder(terrain, w.RequiredHq.Position);
        _openGround ??= GroundDistanceField.From(terrain, hq, _solids);
        Vector2 footprint = w.Footprint(type);
        var after = GroundDistanceField.From(terrain, hq, [.. _solids, Solid(position, footprint)]);
        bool closes = !after.StillReachesEverywhere(_openGround)
            || after.CountApproaches(position, footprint, w.Roster.WorkerInteractionReach) < w.Tuning.NeighbourOpenSpots
            || w.Buildings.Any(building => building.IsAlive && IsHemmedIn(building.Position, building.Footprint))
            || w.Match.Deposits.Any(deposit => deposit.Fill == null && !deposit.IsDepleted && IsHemmedIn(deposit.Position, deposit.Footprint));
        if (closes)
        {
            _closing.Add((type, cells));
        }

        return closes;

        // Only what this site takes room from: what had too little before is no reason to build nothing any more.
        bool IsHemmedIn(Vector3 center, Vector2 size)
        {
            int left = after.CountApproaches(center, size, w.Roster.WorkerInteractionReach);
            return left < w.Tuning.NeighbourOpenSpots && left < _openGround.CountApproaches(center, size, w.Roster.WorkerInteractionReach);
        }
    }

    /// <summary>Forgets what was worked out for other buildings than those the Side knows of now.</summary>
    private void NoteStandingBuildings(BotWorld w)
    {
        BuildingState[] known = [.. w.Match.Buildings.Where(building => building.IsAlive && (building.Side == w.Side || w.Match.Fog.HasDiscovered(w.Side, building.Id)))];
        DepositState[] deposits = [.. w.Match.Deposits.Where(deposit => deposit.Fill == null && !deposit.IsDepleted)];
        BotFillGround? fill = w.Fill;
        EntityId[] standing = [.. known.Select(building => building.Id), .. deposits.Select(deposit => deposit.Id)];
        if (_openGround != null && _closingFill == fill?.Version && _closingBuildings.SequenceEqual(standing))
        {
            return;
        }

        _closing.Clear();
        _closingFill = fill?.Version;
        _closingBuildings.Clear();
        _closingBuildings.AddRange(standing);
        _openGround = null;
        _solids.Clear();
        _solids.AddRange(known.Select(building => Solid(building.Position, building.Footprint)));
        _solids.AddRange(deposits.Select(deposit => GroundRect.Around(deposit.Position, deposit.Footprint)));

        // In a wood the pieces hem each other in, so only the ways past them count.
        _solids.AddRange((fill?.Standing ?? []).Select(piece => Solid(piece.Position, piece.Footprint)));
    }

    /// <summary>A building's footprint, a little larger so that nobody walks along the seam between two that touch.</summary>
    private static GroundRect Solid(Vector3 center, Vector2 footprint) => GroundRect.Around(center, footprint + new Vector2(0.1f, 0.1f));

    /// <summary>The Map's ground; level ground of its size in a match without a Map.</summary>
    private MapTerrain GroundOf(BotWorld w) =>
        w.Match.Map?.Terrain ?? (_flatGround ??= MapTerrain.CreateFlat(w.Match.BuildGrid.CellsX, w.Match.BuildGrid.CellsZ));

    private static int CellUnder(MapTerrain terrain, Vector3 point) => terrain.TryWorldToCell(point, out int x, out int z) ? terrain.Index(x, z) : 0;
}
