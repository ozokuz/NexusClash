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

    /// <summary>What woods hide as far as the Team knows them: a piece it never saw stands as the Map had it, and one nobody sees hides nothing.</summary>
    private readonly FillSight? _fills;
    private readonly ValueList<FillRecord> _fillRecords;
    private ValueList<DepositView>? _deposits;

    /// <summary>The Cover of the Glades in the last view.</summary>
    private List<Glades.CoverScreen> _screens = [];

    /// <param name="settings">What the match started from: its format, its Map, whose cliffs and woods block sight, and its Environment.</param>
    /// <param name="side">The viewer's Side.</param>
    /// <param name="definitions">The match's definitions, which give each Unit's and building's sight.</param>
    public ViewFog(MatchStartSettings settings, SideId side, MatchDefinitions definitions)
    {
        System.ArgumentNullException.ThrowIfNull(settings);
        System.ArgumentNullException.ThrowIfNull(definitions);
        GeneratedMap? map = settings.Map;
        _terrain = map?.Terrain;
        _definitions = definitions;
        (Width, Height, Origin) = SightStamp.GridFor(map?.Size ?? settings.MapSize);
        _fillRecords = definitions.EnvironmentOrDefault(settings.Environment).PlayedIn(definitions.ModeOrDefault(settings.Mode).Id).Fills;
        _fills = FillSight.For(Origin, Width, Height, _terrain, _fillRecords);
        for (int i = 0; i < (map?.Fill?.Pieces.Count ?? 0); i++)
        {
            if (FillOf(map!.Fill!.FillOf(i)) is FillRecord fill)
            {
                _fills?.Set(map.Fill.Pieces[i], fill, stands: true);
            }
        }

        _fog = new TeamFog(MatchFormats.TeamOf(settings.Format, side), MatchFormats.AlliesOf(settings.Format, side), Width * Height);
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

        TakeDeposits(view);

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
                Stamp(cells, unit.Position, unit.SightLimit is float limit ? SimMath.Min(range, limit) : range, isAloft: unit.Conditions.HasFlag(UnitConditionFlags.Aloft));
            }
        }

        foreach (AbilityAreaView area in view.Areas)
        {
            if (IsOnTeam(view, area.Side) && _definitions.GetAbility(area.Ability).Effect is DamageStorm { SightRange: > 0f } storm)
            {
                Stamp(cells, area.Position, storm.SightRange);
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

    private void Stamp(VisibilityState[] cells, Vector3 center, float range, int levelsUp = 0, bool isAloft = false) =>
        SightStamp.StampCircle(cells, Width, Height, Origin, _terrain, center, range, levelsUp, _screens, _fills == null || isAloft ? default : _fills.From(center, range, levelsUp));

    /// <summary>Takes in the Deposits the Team knows. A Guest's view keeps its list while none of them changed.</summary>
    private void TakeDeposits(MatchView view)
    {
        if (ReferenceEquals(view.Deposits, _deposits))
        {
            return;
        }

        _deposits = view.Deposits;
        _fog.MutableDiscoveredDeposits.Clear();
        _fog.MutableLastSeenYields.Clear();
        foreach (DepositView deposit in view.Deposits)
        {
            _fog.MutableDiscoveredDeposits.Add(deposit.Id);
            _fog.MutableLastSeenYields[deposit.Id] = TeamFog.MemoryOf(deposit.Yield, deposit.StandsEmpty);
            if (_fills != null && FillOf(deposit.Fill) is FillRecord fill)
            {
                _fills.Set(deposit.Position, fill, !deposit.IsDepleted);
            }
        }
    }

    private FillRecord? FillOf(DefinitionId? id)
    {
        foreach (FillRecord fill in _fillRecords)
        {
            if (fill.Id == id)
            {
                return fill;
            }
        }

        return null;
    }

    /// <summary>Whether <paramref name="side"/> is on the Team now. One the view doesn't list is on the Team it started on.</summary>
    private bool IsOnTeam(MatchView view, SideId side) => view.SideOf(side) is SideView listed ? listed.Team == _fog.Team : _fog.Sides.Contains(side);
}
