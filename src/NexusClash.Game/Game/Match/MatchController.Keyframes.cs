using System;
using System.Collections.Generic;
using Godot;
using NexusClash.Data;
using NexusClash.Entities;
using NexusClash.Entities.Buildings;
using NexusClash.Entities.Deposits;
using NexusClash.Entities.Robots;
using NexusClash.Simulation;
using NexusClash.World;

namespace NexusClash.Match;

/// <summary>
/// Keyframes of the simulation (ADR 0009): <see cref="CaptureKeyframe"/> copies every piece of
/// simulation state between two ticks, and <see cref="RestoreKeyframe"/> puts the match back to it,
/// keeping the Robots and buildings that still stand, freeing those made since and spawning again
/// those destroyed since, each under its own NetId, then rebaking the navigation mesh.
/// </summary>
public sealed partial class MatchController
{
    /// <summary>Raised after <see cref="RestoreKeyframe"/> has put the match back to a keyframe.</summary>
    public event Action<MatchKeyframe>? KeyframeRestored;

    /// <summary>The whole simulation state now, between two ticks. Not during a tick.</summary>
    public MatchKeyframe CaptureKeyframe()
    {
        if (_inTick)
        {
            throw new InvalidOperationException("A keyframe can only be taken between ticks.");
        }

        if (!_initialized)
        {
            InitializeMatch();
        }

        List<MatchKeyframe.SideKeyframe> sideFrames = new();
        List<Robot> liveRobots = new();
        List<Building> liveBuildings = new();
        foreach (SideId sideId in Sides)
        {
            if (!_sides.TryGetValue(sideId, out SideState? side))
            {
                continue;
            }

            List<int> robotIds = new();
            foreach (Robot robot in side.Robots)
            {
                if (IsLive(robot))
                {
                    robotIds.Add(robot.NetId);
                    liveRobots.Add(robot);
                }
            }

            List<int> buildingIds = new();
            foreach (Building building in side.Buildings)
            {
                if (IsLive(building))
                {
                    buildingIds.Add(building.NetId);
                    liveBuildings.Add(building);
                }
            }

            sideFrames.Add(new MatchKeyframe.SideKeyframe(
                sideId, side.Stockpile.Amounts, side.ReservedRobotSlots, robotIds.ToArray(), buildingIds.ToArray()));
        }

        liveRobots.Sort(static (a, b) => a.NetId.CompareTo(b.NetId));
        liveBuildings.Sort(static (a, b) => a.GetIndex().CompareTo(b.GetIndex()));
        List<Robot.Keyframe> robotFrames = liveRobots.ConvertAll(robot => robot.CaptureKeyframe(this));
        List<Building.Keyframe> buildingFrames = liveBuildings.ConvertAll(building => building.CaptureKeyframe(this));

        List<(int, int)> depositFrames = new();
        foreach (Deposit deposit in _deposits)
        {
            depositFrames.Add((deposit.NetId, deposit.RemainingYield));
        }

        List<SideId[]> groups = _defeatGroups.ConvertAll(static group => group.ToArray());
        return new MatchKeyframe(
            _currentTick, _random.State, _result, _winningSide, _endReason, _interruptedReason, groups,
            _navigationVersion, _netIds.NextNetId, sideFrames, robotFrames, buildingFrames, depositFrames,
            _fogOfWar != null && _fogOfWar.IsInitialized ? _fogOfWar.CaptureKeyframe() : null);
    }

    /// <summary>
    /// Puts the match back to <paramref name="keyframe"/>, earlier or later than now, and lets the
    /// simulation run again if it was halted. Not during a tick.
    /// </summary>
    public void RestoreKeyframe(MatchKeyframe keyframe)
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

        HashSet<int> keptRobots = new();
        foreach (Robot.Keyframe robot in keyframe.Robots)
        {
            keptRobots.Add(robot.Entity.NetId);
        }

        HashSet<int> keptBuildings = new();
        foreach (Building.Keyframe building in keyframe.Buildings)
        {
            keptBuildings.Add(building.Entity.NetId);
        }

        // Let go first: removing a Robot or building below runs its exit, which touches others.
        foreach (Robot robot in AllLive(static side => side.Robots))
        {
            robot.ReleaseForKeyframe();
        }

        foreach (Robot robot in AllLive(static side => side.Robots))
        {
            if (!keptRobots.Contains(robot.NetId))
            {
                RemoveForKeyframe(robot);
            }
        }
        foreach (Building building in AllLive(static side => side.Buildings))
        {
            if (!keptBuildings.Contains(building.NetId))
            {
                RemoveForKeyframe(building);
            }
        }

        Dictionary<int, Building> buildingsById = new();
        foreach (Building.Keyframe frame in keyframe.Buildings)
        {
            Building building = FindOrSpawnBuilding(frame);
            buildingsById[frame.Entity.NetId] = building;
            // In keyframe order at the end of its container: the navigation bake reads that order.
            building.GetParent()?.MoveChild(building, -1);
        }

        Dictionary<int, Robot> robotsById = new();
        foreach (Robot.Keyframe frame in keyframe.Robots)
        {
            robotsById[frame.Entity.NetId] = FindOrSpawnRobot(frame);
        }

        foreach ((int netId, int remaining) in keyframe.Deposits)
        {
            if (_netIds.TryGetDeposit(netId, out Deposit? deposit) && deposit != null)
            {
                deposit.RestoreKeyframeYield(remaining);
            }
        }

        foreach (Building.Keyframe frame in keyframe.Buildings)
        {
            buildingsById[frame.Entity.NetId].RestoreKeyframe(frame, this);
        }

        foreach (Robot.Keyframe frame in keyframe.Robots)
        {
            robotsById[frame.Entity.NetId].RestoreKeyframe(frame, this);
        }

        foreach (MatchKeyframe.SideKeyframe frame in keyframe.Sides)
        {
            if (_sides.TryGetValue(frame.Side, out SideState? side))
            {
                side.RestoreKeyframe(
                    frame.Stockpile,
                    frame.ReservedRobotSlots,
                    Array.ConvertAll(frame.Robots, id => robotsById[id]),
                    Array.ConvertAll(frame.Buildings, id => buildingsById[id]));
            }
        }

        _currentTick = keyframe.Tick;
        _random.Restore(keyframe.RandomState);
        _result = keyframe.Result;
        _winningSide = keyframe.WinningSide;
        _endReason = keyframe.EndReason;
        _interruptedReason = keyframe.InterruptedReason;
        ResetDefeats();
        foreach (SideId[] group in keyframe.DefeatGroups)
        {
            _defeatGroups.Add(new List<SideId>(group));
            _defeated.UnionWith(group);
        }
        _netIds.NextNetId = keyframe.NextNetId;
        _simulationHalted = false;

        RebakeNavigationSync();
        _navigationVersion = keyframe.NavigationVersion;
        if (keyframe.Fog != null && _fogOfWar != null && _fogOfWar.IsInitialized)
        {
            _fogOfWar.RestoreKeyframe(keyframe.Fog, this);
        }

        KeyframeRestored?.Invoke(keyframe);
    }

    /// <summary>How a keyframe holds <paramref name="entity"/>: by NetId while it is live here, else as itself.</summary>
    internal KeyframeRef RefOf(SideEntity? entity)
    {
        if (entity == null)
        {
            return default;
        }

        return _netIds.TryGetEntity(entity.NetId, out SideEntity? mapped) && mapped == entity && entity.IsAlive
            ? new KeyframeRef(entity.NetId, null)
            : new KeyframeRef(0, entity);
    }

    /// <summary>How a keyframe holds <paramref name="deposit"/>: by NetId while it is listed here, else as itself.</summary>
    internal KeyframeRef RefOf(Deposit? deposit)
    {
        if (deposit == null)
        {
            return default;
        }

        return _netIds.TryGetDeposit(deposit.NetId, out Deposit? mapped) && mapped == deposit
            ? new KeyframeRef(deposit.NetId, null)
            : new KeyframeRef(0, deposit);
    }

    /// <summary>The entity <paramref name="reference"/> names, after its keyframe is restored.</summary>
    internal T? Resolve<T>(KeyframeRef reference) where T : GodotObject
    {
        if (reference.Gone != null)
        {
            return reference.Gone as T;
        }

        if (reference.NetId == 0)
        {
            return null;
        }

        if (_netIds.TryGetEntity(reference.NetId, out SideEntity? entity))
        {
            return entity as T;
        }

        return _netIds.TryGetDeposit(reference.NetId, out Deposit? deposit) ? deposit as T : null;
    }

    private bool IsLive(SideEntity entity) =>
        GodotObject.IsInstanceValid(entity) && entity.IsAlive
        && _netIds.TryGetEntity(entity.NetId, out SideEntity? mapped) && mapped == entity;

    private List<T> AllLive<T>(Func<SideState, IReadOnlyList<T>> listOf) where T : SideEntity
    {
        List<T> all = new();
        foreach (SideState side in _sides.Values)
        {
            foreach (T entity in listOf(side))
            {
                if (IsLive(entity))
                {
                    all.Add(entity);
                }
            }
        }

        return all;
    }

    /// <summary>Takes an entity made after the keyframe out of the match; leaving the tree unregisters it.</summary>
    private static void RemoveForKeyframe(SideEntity entity)
    {
        entity.GetParent()?.RemoveChild(entity);
        entity.QueueFree();
    }

    private Robot FindOrSpawnRobot(Robot.Keyframe frame)
    {
        int netId = frame.Entity.NetId;
        if (_netIds.TryGetRobot(netId, out Robot? existing) && existing != null && IsLive(existing))
        {
            return existing;
        }

        Node parent = _robotsContainer ?? (Node)this;
        Robot robot = ArenaBuilder.CreateRobotNode(frame.Entity.Side, frame.Type, frame.Entity.Position, frame.Entity.Rotation.Y, _config, parent);
        robot.Name = $"{frame.Entity.Side}_{frame.Type}_Net{netId}";
        robot.SetNetId(netId);
        KeepOnGround(robot);
        _netIds.SetRobot(netId, robot);
        return robot;
    }

    private Building FindOrSpawnBuilding(Building.Keyframe frame)
    {
        int netId = frame.Entity.NetId;
        if (_netIds.TryGetBuilding(netId, out Building? existing) && existing != null && IsLive(existing))
        {
            return existing;
        }

        Node parent = _buildingsContainer ?? (Node)this;
        Building building = ArenaBuilder.CreateBuildingNode(
            $"{frame.Entity.Side}_{frame.Type}_Net{netId}",
            frame.Entity.Position,
            frame.Entity.Side,
            frame.Type,
            _config,
            parent,
            startUnderConstruction: frame.IsUnderConstruction);
        building.SetNetId(netId);
        _netIds.SetBuilding(netId, building);
        if (frame.Type == BuildingType.HQ)
        {
            RegisterHq(building);
        }

        return building;
    }
}
