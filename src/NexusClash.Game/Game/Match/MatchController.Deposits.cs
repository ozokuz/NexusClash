using System.Collections.Generic;
using Godot;
using NexusClash.Entities.Deposits;
using NexusClash.Simulation.Goods;
using NexusClash.Simulation.MapGeneration;
using NexusClash.Simulation.Matches;
using NexusClash.Simulation.Navigation;
using NexusClash.World;
using SimulationMatch = NexusClash.Simulation.Matches.Match;

namespace NexusClash.Match;

/// <summary>
/// The simulation's <see cref="SimulationMatch"/> behind this controller, ticked inside the
/// controller's own tick, and the Deposit views drawn from it: nodes reconciled against the match's
/// Deposits by entity id once per tick, fully resynced when a restore moves the view epoch.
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
            RampBuildClearance = _config.MapGeneration.RampBuildClearance,
            FogOfWar = _fogOfWar != null,
            MapSize = MapSize.ToNumerics(),
            SidesKnowingEnemyHqs = SidesKnowingEnemyHqs(),
        };
        // A match without a Map has no pathfinder; nothing paths on this stand-in.
        IPathfinder pathfinder = _pathfinder ?? new DotRecastPathfinder(MapTerrain.CreateFlat(1, 1));
        _simulation = new SimulationMatch(settings, Definitions!, pathfinder);
        _simulation.Fog.UnboundSight = this;
        _simulation.OrderApplied += OnOrderApplied;
        _netIds.UseAllocator(() => _simulation.AllocateEntityId().Value);
        _simulation.RobotProduced += OnRobotProduced;
        foreach (NavObstacle obstacle in _terrainObstacles)
        {
            _simulation.AddTerrainObstacle(obstacle);
        }
        _random = _simulation.Random;
        _drawnViewEpoch = _simulation.ViewEpoch;
    }

    /// <summary>Lists <paramref name="deposit"/> in the match, adding it to the simulation (as tests stage Deposits) when no match holds it yet.</summary>
    public void RegisterDeposit(Deposit? deposit)
    {
        if (deposit == null)
        {
            return;
        }

        if (_simulation != null && !deposit.IsBound)
        {
            Vector3 position = deposit.IsInsideTree() ? deposit.GlobalPosition : deposit.Position;
            deposit.Bind(_simulation, _simulation.AddDeposit(deposit.ResourceType, position.ToNumerics(), deposit.MaxYield));
        }

        _netIds.AssignDepositNetIdIfNeeded(deposit);
        if (!_deposits.Contains(deposit))
        {
            _deposits.Add(deposit);
            deposit.Depleted -= HandleDepositDepleted;
            deposit.Depleted += HandleDepositDepleted;
        }
    }

    /// <summary>
    /// Brings the Deposit views in line with the match: redraws each by entity id, and after a
    /// restore (a new view epoch) also spawns views the match holds but no node draws and frees
    /// views of Deposits the match no longer holds.
    /// </summary>
    private void ReconcileDepositViews()
    {
        if (_simulation == null)
        {
            return;
        }

        if (_drawnViewEpoch != _simulation.ViewEpoch)
        {
            _drawnViewEpoch = _simulation.ViewEpoch;
            ResyncDepositViews(_simulation);
        }

        foreach (Deposit deposit in _deposits)
        {
            if (deposit.IsBound && GodotObject.IsInstanceValid(deposit))
            {
                deposit.SyncView();
            }
        }
    }

    private void ResyncDepositViews(SimulationMatch simulation)
    {
        HashSet<EntityId> drawn = new();
        for (int i = _deposits.Count - 1; i >= 0; i--)
        {
            Deposit deposit = _deposits[i];
            if (!deposit.IsBound)
            {
                continue;
            }

            if (simulation.TryGetDeposit(deposit.Id, out _) && GodotObject.IsInstanceValid(deposit))
            {
                drawn.Add(deposit.Id);
                continue;
            }

            _deposits.RemoveAt(i);
            if (GodotObject.IsInstanceValid(deposit))
            {
                deposit.GetParent()?.RemoveChild(deposit);
                deposit.QueueFree();
            }
        }

        if (_config == null || _depositsContainer == null)
        {
            return;
        }

        foreach (DepositState state in simulation.Deposits)
        {
            if (!drawn.Contains(state.Id))
            {
                RegisterDeposit(DepositSpawner.SpawnView(simulation, state, _config, _depositsContainer));
            }
        }
    }
}
