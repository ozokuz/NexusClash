using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using NexusClash.Simulation.Buildings;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Matches;
using NexusClash.Simulation.Navigation;
using NexusClash.Simulation.Views;
using NexusClash.Simulation.Weather;

namespace NexusClash.Simulation.Cover;

/// <summary>
/// The cover from the coming Storm, or the air to breathe, as a viewer knows it, worked out from nothing but its <see cref="MatchView"/>: the same for a player on the Host, a LAN
/// Guest, a Spectator and a Replay, and it gives nothing away. A tree felled out of sight still stands in it, and nothing has a lee before
/// the viewer knows the wind.
/// </summary>
public sealed class KnownCover
{
    private readonly MatchDefinitions _definitions;
    private readonly EnvironmentRecord _environment;
    private readonly List<DefinitionId> _kinds = [];
    private readonly StormRecord? _storm;
    private readonly BuildingCovers _buildingCovers;
    private int _stormNumber;

    /// <summary>How much of its ground a low fire warms in the Storm, in percent: the coming one for cover from it, and only the one that blows for where it is warm now.</summary>
    private int HearthPercent { get; set; } = 100;
    private TeamId _team = TeamId.Neutral;

    /// <summary>The Deposits as they were when their cover was last worked out.</summary>
    private ValueList<DepositView> _deposits = [];

    /// <summary>How many pieces of a fill stand on each cell, as the viewer knows; null where the world has no fill.</summary>
    private readonly int[]? _pieces;
    private int _piecesVersion;

    /// <summary>No Deposit covers ground farther from its middle than this, in metres.</summary>
    private float _farthest;

    private KnownCover(MatchDefinitions definitions, MatchStartSettings settings, EnvironmentRecord environment, DefinitionId? kind)
    {
        _definitions = definitions;
        _environment = environment;
        _buildingCovers = new BuildingCovers(environment);
        Map = new CoverMap(settings.Map?.Size ?? settings.MapSize, settings.Map?.Terrain, environment.Covers);
        _pieces = environment.Fills.Count > 0 ? new int[Map.CellsX * Map.CellsZ] : null;
        if (kind is DefinitionId only)
        {
            _kinds.Add(only);
        }
        else
        {
            _storm = environment.Storm;
        }
    }

    /// <summary>The sources and what they cover.</summary>
    public CoverMap Map { get; }

    /// <summary>Goes up whenever <see cref="ShareAt"/> or <see cref="IsOpen"/> may have changed for any cell.</summary>
    public int Version => Map.Version + _piecesVersion;

    /// <summary>True once the viewer knows where there is cover, for which it may have to know the wind, and there is any against the coming Storm.</summary>
    public bool IsKnown { get; private set; }

    /// <summary>The cover of a match with <paramref name="settings"/>; null when no Storm comes in it that anything could cover from.</summary>
    public static KnownCover? For(MatchDefinitions definitions, MatchStartSettings settings)
    {
        System.ArgumentNullException.ThrowIfNull(definitions);
        System.ArgumentNullException.ThrowIfNull(settings);
        MatchModeRecord mode = definitions.ModeOrDefault(settings.Mode);
        EnvironmentRecord environment = definitions.EnvironmentOrDefault(settings.Environment).PlayedIn(mode.Id);
        return mode.Weather != null && environment.Covers.Count > 0 && environment.Storm != null ? new KnownCover(definitions, settings, environment, null) : null;
    }

    /// <summary>Where the people of a match with <paramref name="settings"/> can breathe; null when nobody in it carries air.</summary>
    public static KnownCover? ForAir(MatchDefinitions definitions, MatchStartSettings settings)
    {
        System.ArgumentNullException.ThrowIfNull(definitions);
        System.ArgumentNullException.ThrowIfNull(settings);
        EnvironmentRecord environment = definitions.EnvironmentOrDefault(settings.Environment).PlayedIn(definitions.ModeOrDefault(settings.Mode).Id);
        return environment.Air is AirRecord air ? new KnownCover(definitions, settings, environment, air.Kind) : null;
    }

    /// <summary>Where it is warm in a match with <paramref name="settings"/>; null in a world where nothing freezes.</summary>
    public static KnownCover? ForWarmth(MatchDefinitions definitions, MatchStartSettings settings)
    {
        System.ArgumentNullException.ThrowIfNull(definitions);
        System.ArgumentNullException.ThrowIfNull(settings);
        EnvironmentRecord environment = definitions.EnvironmentOrDefault(settings.Environment).PlayedIn(definitions.ModeOrDefault(settings.Mode).Id);
        return environment.Warmth is WarmthRecord warmth ? new KnownCover(definitions, settings, environment, warmth.Kind) : null;
    }

    /// <summary>Where the ceiling holds in a match with <paramref name="settings"/>; null in a world where none comes down.</summary>
    public static KnownCover? ForCeiling(MatchDefinitions definitions, MatchStartSettings settings)
    {
        System.ArgumentNullException.ThrowIfNull(definitions);
        System.ArgumentNullException.ThrowIfNull(settings);
        EnvironmentRecord environment = definitions.EnvironmentOrDefault(settings.Environment).PlayedIn(definitions.ModeOrDefault(settings.Mode).Id);
        return environment.ComingDeposits?.Ceiling is CeilingRecord ceiling ? new KnownCover(definitions, settings, environment, ceiling.Kind) : null;
    }

    /// <summary>Takes in what <paramref name="view"/> shows. Cheap while no source changed.</summary>
    /// <param name="side">Whose people cover counts for; Neutral for a Spectator.</param>
    public void Update(MatchView view, SideId side)
    {
        System.ArgumentNullException.ThrowIfNull(view);
        ChooseKinds(view.Weather);
        _team = view.SideOf(side)?.Team ?? TeamId.Neutral;
        Map.Begin(view.Weather?.WindYaw);
        foreach (BuildingView building in view.Buildings)
        {
            if (building.IsUnderConstruction != true && _buildingCovers.Of(_definitions.GetBuilding(building.Definition)) is { Count: > 0 } covers)
            {
                bool isWorking = (building.Conditions & (BuildingConditionFlags.Broken | BuildingConditionFlags.ClosedForTier | BuildingConditionFlags.NoAir)) == 0;
                if (_environment.Warmth is WarmthRecord warmth && building.Conditions.HasFlag(BuildingConditionFlags.FireLow) && HearthPercent < 100)
                {
                    covers = warmth.Low(covers, HearthPercent);
                }

                Map.Put(building.Id, covers, building.Position, building.Footprint, view.SideOf(building.Side)?.Team ?? TeamId.Neutral, isWorking);
            }
        }

        Map.End();
        TakeDeposits(view.Deposits);
    }

    /// <summary>There may be thousands, of which few change from one view to the next. Both lists are in entity-id order.</summary>
    private void TakeDeposits(ValueList<DepositView> deposits)
    {
        if (ReferenceEquals(deposits, _deposits))
        {
            return;
        }

        int old = 0;
        foreach (DepositView deposit in deposits)
        {
            for (; old < _deposits.Count && _deposits[old].Id.Value < deposit.Id.Value; old++)
            {
                Take(_deposits[old], null);
            }

            Take(old < _deposits.Count && _deposits[old].Id == deposit.Id ? _deposits[old++] : null, deposit);
        }

        for (; old < _deposits.Count; old++)
        {
            Take(_deposits[old], null);
        }

        _deposits = deposits;
    }

    private void Take(DepositView? before, DepositView? after)
    {
        bool stood = before is { IsDepleted: false };
        bool stands = after is { IsDepleted: false };
        if (_pieces != null && stood != stands && (after ?? before) is { Fill: not null } piece)
        {
            _piecesVersion++;
            foreach (int cell in Map.CellsUnder(piece.Position, piece.Footprint))
            {
                _pieces[cell] += stands ? 1 : -1;
            }
        }

        bool covered = before != null && GivesCover(before);
        bool covers = after != null && GivesCover(after);
        if (covers && !covered)
        {
            foreach (CoverRecord cover in CoversOf(after!))
            {
                _farthest = SimMath.Max(_farthest, cover.Reach + cover.Spread + after!.Footprint.X + after.Footprint.Y);
            }

            Map.Stand(after!.Id, CoversOf(after), after.Position, after.Footprint, TeamId.Neutral);
        }
        else if (covered && !covers)
        {
            Map.Leave(before!.Id);
        }
    }

    /// <summary>What cover counts against the coming Storm, as not every Storm of a world has the same Hazards.</summary>
    private void ChooseKinds(WeatherView? weather)
    {
        if (_storm != null && weather != null && weather.KnownNumber != _stormNumber)
        {
            _stormNumber = weather.KnownNumber;
            _kinds.Clear();
            foreach (HazardRecord hazard in weather.IsUnnamed ? [] : _storm.OfNumber(weather.Number).Hazards)
            {
                if (!hazard.OnlyPushes && hazard.CoveredBy is DefinitionId kind && !_kinds.Contains(kind))
                {
                    _kinds.Add(kind);
                }
            }
        }

        bool isNear = weather?.Phase == WeatherPhase.Storm || (_storm != null && weather is { Phase: WeatherPhase.Omen, IsUnnamed: false });
        HearthPercent = isNear ? _environment.Storm?.OfNumber(weather!.Number).HearthPercent ?? 100 : 100;
        IsKnown = _kinds.Count > 0 && (weather?.WindYaw != null || _kinds.TrueForAll(kind => _environment.Covers.Any(each => each.Id == kind && each.Direction == CoverDirection.Fixed)));
    }

    /// <summary>True where nothing of the coming Storm that cover helps against gets to.</summary>
    public bool IsCovered(Vector3 place) => _kinds.Count > 0 && _kinds.TrueForAll(kind => Map.IsCovered(kind, place, _team));

    /// <summary>True for a building that the coming Storm spares, standing at <paramref name="center"/> on <paramref name="size"/> metres.</summary>
    public bool IsCovered(Vector3 center, Vector2 size) => _kinds.Count > 0 && _kinds.TrueForAll(kind => Map.IsCovered(kind, center, size, _team));

    /// <summary>How much of the cover that cell number <paramref name="cell"/> needs it has, in percent, 100 for all.</summary>
    public int ShareAt(int cell)
    {
        int least = _kinds.Count == 0 ? 0 : CoverMap.Full;
        foreach (DefinitionId kind in _kinds)
        {
            least = SimMath.Min(least, Map.ShareAt(kind, cell, _team));
        }

        return least;
    }

    /// <summary>
    /// False for a cell under a piece of a fill, or in a gap between pieces too narrow to stand two abreast. Most of a wood lies in the lee of its own trees, and marking
    /// that would hide where it matters: the open ground beside the wood.
    /// </summary>
    public bool IsOpen(int cell)
    {
        if (_pieces == null)
        {
            return true;
        }

        int x = cell % Map.CellsX;
        int z = cell / Map.CellsX;
        return IsFree(x, z) && (AreFree(x - 1, z - 1) || AreFree(x, z - 1) || AreFree(x - 1, z) || AreFree(x, z));
    }

    /// <summary>True for a cell to show as covered: covered in full, and <see cref="IsOpen"/>.</summary>
    public bool IsMarked(int cell) => ShareAt(cell) >= CoverMap.Full && IsOpen(cell);

    /// <summary>True when nothing of a fill stands on the four cells from (<paramref name="x"/>, <paramref name="z"/>) on.</summary>
    private bool AreFree(int x, int z) => IsFree(x, z) && IsFree(x + 1, z) && IsFree(x, z + 1) && IsFree(x + 1, z + 1);

    private bool IsFree(int x, int z) => x >= 0 && z >= 0 && x < Map.CellsX && z < Map.CellsZ && _pieces![(z * Map.CellsX) + x] == 0;

    /// <summary>The buildings of the viewer's own Team that stay under cover only as long as <paramref name="source"/> stands, in the order of <paramref name="view"/>.</summary>
    public IReadOnlyList<BuildingView> SparedBy(EntityId source, MatchView view)
    {
        System.ArgumentNullException.ThrowIfNull(view);
        List<BuildingView> spared = [];
        foreach (BuildingView building in view.Buildings)
        {
            if (view.SideOf(building.Side)?.Team == _team && _kinds.Exists(kind => Map.DependsOn(source, kind, building.Position, building.Footprint, _team)))
            {
                spared.Add(building);
            }
        }

        return spared;
    }

    /// <summary>
    /// The Deposits that keep the coming Storm off a building of the viewer's own Team, or off one it means to place at <paramref name="planned"/>, also those it
    /// could do without.
    /// </summary>
    public IReadOnlySet<EntityId> Guards(MatchView view, NavFootprint? planned = null)
    {
        System.ArgumentNullException.ThrowIfNull(view);
        List<NavFootprint> spared = [];
        if (planned is NavFootprint place && IsCovered(place.Center, place.Size))
        {
            spared.Add(place);
        }

        foreach (BuildingView building in view.Buildings)
        {
            if (view.SideOf(building.Side)?.Team == _team && IsCovered(building.Position, building.Footprint))
            {
                spared.Add(new NavFootprint(building.Position, building.Footprint));
            }
        }

        HashSet<EntityId> guards = [];
        foreach (DepositView deposit in view.Deposits)
        {
            // Of thousands, nearly all are too far off.
            if (spared.Exists(each => SimMath.Abs(each.Center.X - deposit.Position.X) <= _farthest + each.Size.X && SimMath.Abs(each.Center.Z - deposit.Position.Z) <= _farthest + each.Size.Y)
                && GivesCover(deposit) && spared.Exists(each => _kinds.Exists(kind => Map.Helps(deposit.Id, kind, each.Center, each.Size, _team))))
            {
                guards.Add(deposit.Id);
            }
        }

        return guards;
    }

    /// <summary>
    /// The cells a building of <paramref name="record"/>, or what it plants once that is grown, would give cover to at <paramref name="placement"/>, each with true where
    /// that makes it enough together with what stands now.
    /// </summary>
    public IReadOnlyDictionary<int, bool> CellsBehind(BuildingRecord record, Vector3 position, BuildPlacement placement)
    {
        System.ArgumentNullException.ThrowIfNull(record);
        ValueList<CoverRecord> covers = record.Plants is PlantingRecord plants ? _definitions.GetGood(plants.Good).Covers : record.Covers;
        Dictionary<int, bool> cells = [];
        foreach (DefinitionId kind in _kinds)
        {
            int share = 0;
            foreach (CoverRecord cover in covers)
            {
                share += cover.Kind == kind ? cover.Share : 0;
            }

            foreach (int cell in Map.CellsOf(kind, covers, position, BuildGrid.FootprintOf(record, placement.Rotation)))
            {
                cells[cell] = cells.GetValueOrDefault(cell, true) && Map.ShareAt(kind, cell, _team) + share >= CoverMap.Full;
            }
        }

        return cells;
    }

    private bool GivesCover(DepositView deposit) => !deposit.IsDepleted && !deposit.IsYoung && CoversOf(deposit).Count > 0;

    private ValueList<CoverRecord> CoversOf(DepositView deposit) => _definitions.DepositCoversOf(deposit.Good, _environment.FindFill(deposit.Fill));
}
