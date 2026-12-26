using System.Collections.Generic;
using System.Numerics;
using NexusClash.Simulation.Buildings;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Matches;
using NexusClash.Simulation.Views;

namespace NexusClash.Simulation.Cover;

/// <summary>
/// The cover from the coming Storm as a viewer knows it, worked out from nothing but its <see cref="MatchView"/>: the same for a player on the Host, a LAN
/// Guest, a Spectator and a Replay, and it gives nothing away. A tree felled out of sight still stands in it, and nothing has a lee before
/// the viewer knows the wind.
/// </summary>
public sealed class KnownCover
{
    private readonly MatchDefinitions _definitions;
    private readonly Vector2 _depositSize;
    private readonly List<DefinitionId> _kinds = [];
    private TeamId _team = TeamId.Neutral;

    private KnownCover(MatchDefinitions definitions, MatchStartSettings settings, EnvironmentRecord environment)
    {
        _definitions = definitions;
        _depositSize = settings.DepositFootprint;
        Map = new CoverMap(settings.Map?.Size ?? settings.MapSize, settings.Map?.Terrain, environment.Covers);
        foreach (HazardRecord hazard in environment.Storm!.Hazards)
        {
            if (hazard.CoveredBy is DefinitionId kind && !_kinds.Contains(kind))
            {
                _kinds.Add(kind);
            }
        }
    }

    /// <summary>The sources and what they cover.</summary>
    public CoverMap Map { get; }

    /// <summary>True once the viewer knows where the wind of the coming Storm blows to.</summary>
    public bool IsKnown { get; private set; }

    /// <summary>The cover of a match with <paramref name="settings"/>; null when no Storm comes in it that anything could cover from.</summary>
    public static KnownCover? For(MatchDefinitions definitions, MatchStartSettings settings)
    {
        System.ArgumentNullException.ThrowIfNull(definitions);
        System.ArgumentNullException.ThrowIfNull(settings);
        MatchModeRecord mode = definitions.ModeOrDefault(settings.Mode);
        EnvironmentRecord environment = definitions.EnvironmentOrDefault(settings.Environment).PlayedIn(mode.Id);
        return mode.Weather != null && environment.Covers.Count > 0 && environment.Storm != null ? new KnownCover(definitions, settings, environment) : null;
    }

    /// <summary>Takes in what <paramref name="view"/> shows. Cheap while no source changed.</summary>
    /// <param name="side">Whose people cover counts for; Neutral for a Spectator.</param>
    public void Update(MatchView view, SideId side)
    {
        System.ArgumentNullException.ThrowIfNull(view);
        IsKnown = view.Weather?.WindYaw != null;
        _team = view.SideOf(side)?.Team ?? TeamId.Neutral;
        Map.Begin(view.Weather?.WindYaw);
        foreach (BuildingView building in view.Buildings)
        {
            if (building.IsUnderConstruction != true && _definitions.GetBuilding(building.Definition).Covers is { Count: > 0 } covers)
            {
                bool isWorking = (building.Conditions & (BuildingConditionFlags.Broken | BuildingConditionFlags.ClosedForTier)) == 0;
                Map.Put(building.Id, covers, building.Position, building.Footprint, view.SideOf(building.Side)?.Team ?? TeamId.Neutral, isWorking);
            }
        }

        foreach (DepositView deposit in view.Deposits)
        {
            if (!deposit.IsDepleted && !deposit.IsYoung && _definitions.GetGood(deposit.Good).Covers is { Count: > 0 } covers)
            {
                Map.Put(deposit.Id, covers, deposit.Position, _depositSize, TeamId.Neutral);
            }
        }

        Map.End();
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

    /// <summary>The cells a building of <paramref name="record"/>, or what it plants once that is grown, would give cover to at <paramref name="placement"/>, whole or in part.</summary>
    public IReadOnlyCollection<int> CellsBehind(BuildingRecord record, Vector3 position, BuildPlacement placement)
    {
        System.ArgumentNullException.ThrowIfNull(record);
        ValueList<CoverRecord> covers = record.Plants is PlantingRecord plants ? _definitions.GetGood(plants.Good).Covers : record.Covers;
        HashSet<int> cells = [];
        foreach (DefinitionId kind in _kinds)
        {
            cells.UnionWith(Map.CellsOf(kind, covers, position, BuildGrid.FootprintOf(record, placement.Rotation)));
        }

        return cells;
    }
}
