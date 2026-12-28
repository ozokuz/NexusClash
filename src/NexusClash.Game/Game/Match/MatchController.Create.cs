using System.Collections.Generic;
using Godot;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Goods;
using NexusClash.Simulation.MapGeneration;
using NexusClash.Simulation.Matches;
using NexusClash.Simulation.Navigation;
using NexusClash.World;
using SimulationMatch = NexusClash.Simulation.Matches.Match;

namespace NexusClash.Match;

/// <summary>
/// The simulation's <see cref="SimulationMatch"/> behind this controller: built from the Match
/// settings, the definition records and the match's pathfinder when the match initializes, then
/// ticked inside the controller's own tick.
/// </summary>
public sealed partial class MatchController
{
    private SimulationMatch? _simulation;

    /// <summary>The pathfinder built from the Map's terrain (ADR 0012), handed to the simulation; null without a Map.</summary>
    private IPathfinder? _pathfinder;

    /// <summary>The simulation of this match, built when it initializes; null before that.</summary>
    public SimulationMatch? Simulation => _simulation;

    /// <summary>The Event seed of the Replay this match plays back; null for a match that draws its own.</summary>
    internal int? RecordedEventSeed { get; set; }

    /// <summary>The used Centres of the recorded match (<see cref="MatchStartSettings.UsedCentres"/>).</summary>
    private IReadOnlyList<DefinitionId> _recordedUsedCentres = [];

    /// <summary>True when this match drew its own Event seed, so that what this machine hosted before counts and this match will.</summary>
    private bool _isDrawnFresh;

    /// <summary>
    /// The settings the match starts from: the Match settings, the Map and who knows the enemy HQs. Without the
    /// Event seed, which only the match itself gets: a LAN Guest makes these settings too and may not know it.
    /// </summary>
    internal MatchStartSettings StartSettings() => new(_config!.Format, _map?.Seed ?? _config.MapSeed)
    {
        Mode = _config.Mode,
        Environment = _config.Environment,
        Map = _map,
        DepositYieldMultiplier = _config.DepositYieldMultiplier,
        Factions = _config.SideFactions,
        StartingResourcesMultiplier = _config.StartingResourcesMultiplier,
        RampBuildClearance = _config.MapGeneration.RampBuildClearance,
        ClusterDepositFootprint = _config.MapGeneration.DepositFootprint,
        FogOfWar = _fogOfWar != null,
        MapSize = MapSize.ToNumerics(),
        SidesKnowingEnemyHqs = SidesKnowingEnemyHqs(),
    };

    /// <summary>Builds the match from the Match settings, definition records and the match's pathfinder.</summary>
    private void CreateSimulation()
    {
        // A match without a Map has no pathfinder; nothing paths on this stand-in.
        IPathfinder pathfinder = _pathfinder ?? new DotRecastPathfinder(MapTerrain.CreateFlat(1, 1));
        // Nobody may work the Event seed out from the Map seed or an earlier match, so it comes from the system's secure randomness.
        int? givenSeed = RecordedEventSeed ?? App.SceneRoutes.TakeEventSeed();
        int eventSeed = givenSeed ?? System.Security.Cryptography.RandomNumberGenerator.GetInt32(int.MaxValue);
        _isDrawnFresh = givenSeed == null;
        IReadOnlyList<DefinitionId> used = _isDrawnFresh ? App.GameSettings.From(this)?.UsedCentres ?? [] : _recordedUsedCentres;
        _simulation = new SimulationMatch(StartSettings() with { EventSeed = eventSeed, UsedCentres = used }, Definitions!, pathfinder);
    }

    /// <summary>The next match this machine hosts prefers other Glades than this one had.</summary>
    private void RememberGlades()
    {
        if (_isDrawnFresh && _simulation is SimulationMatch played)
        {
            App.GameSettings.From(this)?.AddUsedCentres(played.GladeCentres);
        }
    }
}
