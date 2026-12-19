using System;
using System.Collections.Generic;
using Godot;
using NexusClash.Data;
using NexusClash.Entities;
using NexusClash.Entities.Buildings;
using NexusClash.Entities.Robots;
using NexusClash.Simulation.Buildings;
using NexusClash.Simulation.Matches;
using NexusClash.Simulation.Robots;
using NexusClash.World;

namespace NexusClash.Match;

/// <summary>
/// Keyframes and the state hash are the simulation's (ADR 0009): <see cref="CaptureKeyframe"/> and
/// <see cref="ComputeStateHash"/> hand the match's own. <see cref="RestoreKeyframe"/> puts the match
/// back, then brings the views in line with it: nodes of entities the match no longer holds leave,
/// the match's entities without a node get one, and every node redraws.
/// </summary>
public sealed partial class MatchController
{
    /// <summary>Raised after <see cref="RestoreKeyframe"/> has put the match back to a keyframe.</summary>
    public event Action<SimulationKeyframe>? KeyframeRestored;

    /// <summary>A hash of the whole simulation state as it stands after the last tick.</summary>
    public ulong ComputeStateHash() => _simulation?.ComputeStateHash() ?? 0UL;

    /// <summary>The whole simulation state now, between two ticks. Not during a tick.</summary>
    public SimulationKeyframe CaptureKeyframe()
    {
        if (_inTick)
        {
            throw new InvalidOperationException("A keyframe can only be taken between ticks.");
        }

        if (!_initialized)
        {
            InitializeMatch();
        }

        return _simulation!.CaptureKeyframe();
    }

    /// <summary>
    /// Puts the match back to <paramref name="keyframe"/>, earlier or later than now, and lets the
    /// simulation run again if it was halted. Not during a tick.
    /// </summary>
    public void RestoreKeyframe(SimulationKeyframe keyframe)
    {
        ArgumentNullException.ThrowIfNull(keyframe);
        if (_inTick)
        {
            throw new InvalidOperationException("A keyframe can only be restored between ticks.");
        }

        if (!_initialized)
        {
            InitializeMatch();
        }

        _simulation!.RestoreKeyframe(keyframe);
        _simulation.TakeTickEvents();
        ReconcileDepositViews();
        ResyncEntityViews();
        _simulationHalted = false;

        RestoreNavigation(_simulation.Pathfinder.NavigationVersion);
        if (_fogOfWar != null && _fogOfWar.IsInitialized)
        {
            _fogOfWar.Redraw();
        }

        RefreshView();
        KeyframeRestored?.Invoke(keyframe);
    }

    /// <summary>
    /// Brings the Robot and building nodes in line with the match after a restore: a node whose
    /// entity the match no longer holds alive leaves, every live entity without a node gets one,
    /// and the rest redraw from the match.
    /// </summary>
    private void ResyncEntityViews()
    {
        List<SideEntity> gone = CollectViewsGone();
        foreach (SideEntity entity in gone)
        {
            _views.Remove(entity);
            GetSide(entity.Side).Unlist(entity);
            entity.GetParent()?.RemoveChild(entity);
            entity.QueueFree();
        }

        foreach (BuildingState state in _simulation!.Buildings)
        {
            if (!state.IsAlive)
            {
                continue;
            }

            if (!_views.TryGetBuilding(state.Id, out Building? building))
            {
                building = SpawnBuildingView(state);
            }

            building.RedrawAfterRestore(state);
        }

        foreach (RobotState state in _simulation.Robots)
        {
            if (!state.IsAlive)
            {
                continue;
            }

            if (!_views.TryGetRobot(state.Id, out Robot? robot))
            {
                robot = SpawnRobotView(state);
            }

            robot.RedrawAfterRestore(state);
        }

        foreach (SideState side in _sides.Values)
        {
            side.SortById();
        }
    }

    /// <summary>The Robot and building nodes whose entity the match no longer holds alive, or holds as another kind.</summary>
    private List<SideEntity> CollectViewsGone()
    {
        List<SideEntity> gone = new();
        foreach (SideState side in _sides.Values)
        {
            foreach (Robot robot in side.Robots)
            {
                if (!GodotObject.IsInstanceValid(robot) || robot.IsRemoteView)
                {
                    continue;
                }

                if (!robot.IsAlive || !_simulation!.TryGetRobot(robot.Id, out RobotState state) || !state.IsAlive
                    || state.Definition != DefinitionIds.Of(robot.Type))
                {
                    gone.Add(robot);
                }
            }

            foreach (Building building in side.Buildings)
            {
                if (!GodotObject.IsInstanceValid(building) || building.IsRemoteView)
                {
                    continue;
                }

                if (!building.IsAlive || !_simulation!.TryGetBuilding(building.Id, out BuildingState state) || !state.IsAlive
                    || state.Definition != DefinitionIds.Of(building.Type))
                {
                    gone.Add(building);
                }
            }
        }

        return gone;
    }

    /// <summary>A new node drawing Robot <paramref name="state"/>, listed and registered with its Side.</summary>
    private Robot SpawnRobotView(RobotState state)
    {
        RobotType type = DefinitionIds.RobotTypeOf(state.Definition);
        Node parent = _robotsContainer ?? (Node)this;
        Robot robot = ArenaBuilder.CreateRobotNode(state.Side, type, state.Position.ToGodot(), state.Yaw, _config, parent);
        robot.Name = $"{state.Side}_{type}_{state.Id.Value}";
        KeepOnGround(robot);
        robot.Bind(_simulation!, state.Id);
        _views.Add(robot);
        GetSide(state.Side).RegisterRobot(robot);
        return robot;
    }

    /// <summary>A new node drawing building <paramref name="state"/>, listed and registered with its Side.</summary>
    private Building SpawnBuildingView(BuildingState state)
    {
        BuildingType type = DefinitionIds.BuildingTypeOf(state.Definition);
        Node parent = _buildingsContainer ?? (Node)this;
        Building building = ArenaBuilder.CreateBuildingNode(
            $"{state.Side}_{type}_{state.Id.Value}",
            state.Position.ToGodot(),
            state.Side,
            type,
            _config,
            parent,
            startUnderConstruction: state.IsUnderConstruction);
        building.Bind(_simulation!, state.Id);
        _views.Add(building);
        GetSide(state.Side).RegisterBuilding(building);
        if (type == BuildingType.HQ)
        {
            RegisterHq(building);
        }

        return building;
    }
}
