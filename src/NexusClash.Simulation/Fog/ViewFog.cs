using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.MapGeneration;
using NexusClash.Simulation.Matches;
using NexusClash.Simulation.Views;

namespace NexusClash.Simulation.Fog;

/// <summary>
/// A Team's fog worked out from nothing but the <see cref="MatchView"/>s its viewer receives: what
/// a LAN Guest, which runs no simulation, draws. Each <see cref="Update"/> leaves the cells it saw
/// Explored, then stamps the sight of the Team's Units, buildings and sent storms in the view with the same
/// sight function as the match's <see cref="FogOfWar"/>, and takes the found Deposits (with the
/// Yield last seen) and enemy buildings from the view. It knows no timed reveals: the view already
/// shows what they reveal.
/// </summary>
public sealed class ViewFog
{
    private readonly MapTerrain? _terrain;
    private readonly MatchDefinitions _definitions;
    private readonly TeamFog _fog;
    private ValueList<DepositView>? _deposits;

    /// <summary>The Cover of the Glades in the last view.</summary>
    private List<Glades.CoverScreen> _screens = [];

    /// <param name="format">The match's format, which says who is on <paramref name="side"/>'s Team.</param>
    /// <param name="side">The viewer's Side.</param>
    /// <param name="mapSize">The Map's size in metres, X by Z (the match's Map size).</param>
    /// <param name="terrain">The Map's ground, whose cliffs block sight uphill; null on flat ground.</param>
    /// <param name="definitions">The match's definitions, which give each Unit's and building's sight.</param>
    public ViewFog(MatchFormat format, SideId side, Vector2 mapSize, MapTerrain? terrain, MatchDefinitions definitions)
    {
        System.ArgumentNullException.ThrowIfNull(definitions);
        _terrain = terrain;
        _definitions = definitions;
        (Width, Height, Origin) = SightStamp.GridFor(mapSize);
        _fog = new TeamFog(MatchFormats.TeamOf(format, side), MatchFormats.AlliesOf(format, side), Width * Height);
    }

    /// <summary>Cells across the Map (X).</summary>
    public int Width { get; }

    /// <summary>Cells down the Map (Z).</summary>
    public int Height { get; }

    /// <summary>The Map's corner at cell (0, 0), in world X and Z.</summary>
    public Vector2 Origin { get; }

    /// <summary>The Team's fog as the last view left it.</summary>
    public TeamFog Fog => _fog;

    /// <summary>The grid cell holding <paramref name="position"/>; false when it is off the Map.</summary>
    public bool TryGetCell(Vector3 position, out int x, out int z)
    {
        x = (int)SimMath.Floor((position.X - Origin.X) / FogOfWar.CellSize);
        z = (int)SimMath.Floor((position.Z - Origin.Y) / FogOfWar.CellSize);
        return x >= 0 && x < Width && z >= 0 && z < Height;
    }

    /// <summary>The index of cell (<paramref name="x"/>, <paramref name="z"/>) in <see cref="TeamFog.Cells"/>.</summary>
    public int CellIndex(int x, int z) => z * Width + x;

    /// <summary>Works the Team's fog out again from <paramref name="view"/>, a view for one of its Sides.</summary>
    public TeamFog Update(MatchView view)
    {
        System.ArgumentNullException.ThrowIfNull(view);
        VisibilityState[] cells = _fog.MutableCells;
        for (int i = 0; i < cells.Length; i++)
        {
            if (cells[i] == VisibilityState.Visible)
            {
                cells[i] = VisibilityState.Explored;
            }
        }

        // A Watchtower's own range comes with its view; the rest is as short as the Weather makes it.
        _screens = view.Glades is GladesView glades ? [.. glades.All.Select(glade => glade.Screen())] : [];
        float clear = (view.Weather?.SightPercent ?? 100) / 100f;
        foreach (BuildingView building in view.Buildings)
        {
            if (!building.IsRemembered && IsOnTeam(view, building.Side))
            {
                float range = building.IsUnderConstruction == true
                    ? _definitions.Rules.ConstructionSiteSightRange * clear
                    : building.Post is { WatchRange: > 0f and float watch } ? watch
                    : _definitions.GetBuilding(building.Definition).SightRange * clear;
                Stamp(cells, building.Position, range, building.Post is { WatchRange: > 0f } ? _definitions.GetBuilding(building.Definition).Watch!.LevelsUp : 0);
            }
        }

        foreach (UnitView unit in view.Units)
        {
            if (IsOnTeam(view, unit.Side))
            {
                float range = _definitions.GetUnit(unit.Definition).SightRange * clear;
                Stamp(cells, unit.Position, unit.SightLimit is float limit ? SimMath.Min(range, limit) : range);
            }
        }

        foreach (AbilityAreaView area in view.Areas)
        {
            if (IsOnTeam(view, area.Side) && _definitions.GetAbility(area.Ability).Effect is DamageStorm { SightRange: > 0f } storm)
            {
                Stamp(cells, area.Position, storm.SightRange);
            }
        }

        // A Guest's view keeps its list while no Deposit changed.
        if (!ReferenceEquals(view.Deposits, _deposits))
        {
            _deposits = view.Deposits;
            _fog.MutableDiscoveredDeposits.Clear();
            _fog.MutableLastSeenYields.Clear();
            foreach (DepositView deposit in view.Deposits)
            {
                _fog.MutableDiscoveredDeposits.Add(deposit.Id);
                _fog.MutableLastSeenYields[deposit.Id] = TeamFog.MemoryOf(deposit.Yield, deposit.StandsEmpty);
            }
        }

        // The view lists every enemy building the Team has found and not since seen gone.
        SortedDictionary<EntityId, RememberedBuilding> discovered = _fog.MutableDiscoveredBuildings;
        discovered.Clear();
        foreach (BuildingView building in view.Buildings)
        {
            if (!IsOnTeam(view, building.Side))
            {
                discovered[building.Id] = new RememberedBuilding(
                    building.Side, building.Definition, building.Position, building.Yaw, building.Footprint, building.MaxHp);
            }
        }

        return _fog;
    }

    private void Stamp(VisibilityState[] cells, Vector3 center, float range, int levelsUp = 0) =>
        SightStamp.StampCircle(cells, Width, Height, Origin, _terrain, center, range, levelsUp, _screens);

    /// <summary>Whether <paramref name="side"/> is on the Team now. One the view doesn't list is on the Team it started on.</summary>
    private bool IsOnTeam(MatchView view, SideId side) => view.SideOf(side) is SideView listed ? listed.Team == _fog.Team : _fog.Sides.Contains(side);
}
