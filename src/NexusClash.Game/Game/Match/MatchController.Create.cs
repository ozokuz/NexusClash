using Godot;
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
    private int _drawnViewEpoch;

    /// <summary>The simulation of this match, built when it initializes; null before that.</summary>
    public SimulationMatch? Simulation => _simulation;

    /// <summary>
    /// Builds the match from the Match settings, definition records and the match's pathfinder.
    /// A LAN Guest's match holds no Deposits: the Host sends them.
    /// </summary>
    private void CreateSimulation(bool lanGuest)
    {
        MatchStartSettings settings = new(_config!.Format, _map?.Seed ?? _config.MapSeed)
        {
            Map = lanGuest ? null : _map,
            DepositYieldMultiplier = _config.DepositYieldMultiplier,
            // The Guest never receives another Side's Stockpile; its own arrives in the Host's first snapshot.
            StartingStockpile = lanGuest ? default(GoodAmounts) : _config.StartingStockpile,
            StartingWorkers = Mathf.Max(0, _config.StartingWorkers),
            RampBuildClearance = _config.MapGeneration.RampBuildClearance,
            FogOfWar = _fogOfWar != null,
            MapSize = MapSize.ToNumerics(),
            SidesKnowingEnemyHqs = SidesKnowingEnemyHqs(),
        };
        // A match without a Map has no pathfinder; nothing paths on this stand-in.
        IPathfinder pathfinder = _pathfinder ?? new DotRecastPathfinder(MapTerrain.CreateFlat(1, 1));
        _simulation = new SimulationMatch(settings, Definitions!, pathfinder);
        _simulation.Fog.UnboundSight = this;
        foreach (NavObstacle obstacle in _terrainObstacles)
        {
            _simulation.AddTerrainObstacle(obstacle);
        }
        _drawnViewEpoch = _simulation.ViewEpoch;
    }
}
