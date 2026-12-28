using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using NexusClash.Simulation.Buildings;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Matches;
using NexusClash.Simulation.Navigation;
using NexusClash.Simulation.Views;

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
    private int _stormNumber;
    private TeamId _team = TeamId.Neutral;

    private KnownCover(MatchDefinitions definitions, MatchStartSettings settings, EnvironmentRecord environment, DefinitionId? kind)
    {
        _definitions = definitions;
        _environment = environment;
        Map = new CoverMap(settings.Map?.Size ?? settings.MapSize, settings.Map?.Terrain, environment.Covers);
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
            if (building.IsUnderConstruction != true && _definitions.GetBuilding(building.Definition).Covers is { Count: > 0 } covers)
            {
                bool isWorking = (building.Conditions & (BuildingConditionFlags.Broken | BuildingConditionFlags.ClosedForTier | BuildingConditionFlags.NoAir)) == 0;
                Map.Put(building.Id, covers, building.Position, building.Footprint, view.SideOf(building.Side)?.Team ?? TeamId.Neutral, isWorking);
            }
        }

        foreach (DepositView deposit in view.Deposits)
        {
            if (GivesCover(deposit))
            {
                Map.Put(deposit.Id, CoversOf(deposit), deposit.Position, deposit.Footprint, TeamId.Neutral);
            }
        }

        Map.End();
    }

    /// <summary>What cover counts against the coming Storm, as not every Storm of a world has the same Hazards.</summary>
    private void ChooseKinds(WeatherView? weather)
    {
        if (_storm != null && weather != null && weather.Number != _stormNumber)
        {
            _stormNumber = weather.Number;
            _kinds.Clear();
            foreach (HazardRecord hazard in _storm.OfNumber(weather.Number).Hazards)
            {
                if (hazard.CoveredBy is DefinitionId kind && !_kinds.Contains(kind))
                {
                    _kinds.Add(kind);
                }
            }
        }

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
            if (spared.Count > 0 && GivesCover(deposit)
                && spared.Exists(each => _kinds.Exists(kind => Map.Helps(deposit.Id, kind, each.Center, each.Size, _team))))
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
