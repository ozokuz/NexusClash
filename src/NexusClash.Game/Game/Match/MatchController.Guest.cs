using System.Collections.Generic;
using Godot;
using NexusClash.Data;
using NexusClash.Entities;
using NexusClash.Entities.Buildings;
using NexusClash.Entities.Deposits;
using NexusClash.Entities.Robots;
using NexusClash.Simulation;
using NexusClash.Simulation.Goods;
using NexusClash.Simulation.Matches;
using NexusClash.Simulation.Net;
using NexusClash.Simulation.Views;
using NexusClash.Systems.Combat;
using NexusClash.Systems.Goods;
using NexusClash.World;

namespace NexusClash.Match;

/// <summary>
/// The LAN Guest's side of the match (ADR 0001): no simulation runs here. The Host sends the
/// Guest's <see cref="MatchView"/> and the tick's filtered events after each tick
/// (<see cref="MatchSnapshot"/>); the views draw that view, which becomes <see cref="LastView"/>,
/// and each Robot slides from where it was drawn to where the view puts it over one tick, or jumps
/// there when it moved too far or the match was restored (a new view epoch).
/// </summary>
public sealed partial class MatchController
{
    private const float GuestSnapDistance = 4f;

    private readonly Dictionary<EntityId, GuestPose> _guestPoses = new();
    private readonly HashSet<EntityId> _guestShown = new();
    private readonly List<EntityId> _guestGone = new();
    private readonly HashSet<EntityId> _guestDestroyed = new();
    private ulong _guestViewArrivedMsec;
    private int _guestEpoch = int.MinValue;

    private readonly record struct GuestPose(Vector3 From, float FromYaw, Vector3 To, float ToYaw);

    /// <summary>How far from <paramref name="side"/>'s scene HQ a Host HQ may stand and still be drawn by it.</summary>
    private const float SceneHqMatchDistance = 0.5f;

    /// <summary>
    /// Whether the Host's HQ <paramref name="shown"/> is <paramref name="side"/>'s starting HQ: the one
    /// standing where the Map put the scene HQ. The scene HQ keeps the first id it draws.
    /// </summary>
    private static bool IsSceneHqOf(Building sceneHq, BuildingView shown)
    {
        if (!sceneHq.Id.IsNone)
        {
            return sceneHq.Id == shown.Id;
        }

        Vector3 at = shown.Position.ToGodot();
        Vector3 scene = sceneHq.IsInsideTree() ? sceneHq.GlobalPosition : sceneHq.Position;
        return new Vector2(at.X - scene.X, at.Z - scene.Z).Length() <= SceneHqMatchDistance;
    }

    /// <summary>Draws what the Host sent: every view from <see cref="MatchSnapshot.View"/>, then the events.</summary>
    internal void ShowGuestSnapshot(MatchSnapshot snapshot)
    {
        if (!_initialized)
        {
            InitializeMatch();
        }

        MatchView view = snapshot.View;
        bool jump = view.Epoch != _guestEpoch;
        _guestEpoch = view.Epoch;
        _guestViewArrivedMsec = Time.GetTicksMsec();

        CollectGuestDestroyed(snapshot.Events);
        ShowGuestBuildings(view);
        ShowGuestRobots(view, jump || !IsInsideTree());
        ShowGuestSides(view);
        ShowGuestDeposits(view);
        _lastView = view;
        if (_guestOutcome == null || view.Outcome.IsOver || view.Outcome.DefeatGroups.Count > _guestOutcome.DefeatGroups.Count)
        {
            _guestOutcome = view.Outcome;
        }

        if (_fogOfWar != null && _fogOfWar.IsInitialized)
        {
            _fogOfWar.RefreshVisibility();
        }

        PlayGuestEvents(snapshot.Events);
        ViewUpdated?.Invoke(view);
    }

    /// <summary>Moves the Guest's Robots along from the last view towards the newest, by the time since it came.</summary>
    internal void InterpolateGuestViews()
    {
        if (_guestPoses.Count == 0)
        {
            return;
        }

        float seconds = (Time.GetTicksMsec() - _guestViewArrivedMsec) / 1000f;
        float t = Mathf.Clamp(seconds / NexusClash.Simulation.TickRate.TickSeconds, 0f, 1f);
        foreach (KeyValuePair<EntityId, GuestPose> entry in _guestPoses)
        {
            if (_views.TryGetRobot(entry.Key, out Robot? robot))
            {
                GuestPose pose = entry.Value;
                Place(robot, pose.From.Lerp(pose.To, t), Mathf.LerpAngle(pose.FromYaw, pose.ToYaw, t));
            }
        }
    }

    private void ShowGuestSides(MatchView view)
    {
        foreach (SideView side in view.Sides)
        {
            if (side.Goods is not GoodAmounts goods || !_sides.TryGetValue(side.Side, out SideState? state))
            {
                continue;
            }

            OverwriteGoods(side.Side, goods);
            state.SetReplicatedReservedRobotSlots(Mathf.Max(0, (side.RobotCount ?? 0) - state.LiveRobotCount));
        }
    }

    private void ShowGuestRobots(MatchView view, bool jump)
    {
        _guestShown.Clear();
        foreach (RobotView shown in view.Robots)
        {
            EntityId id = shown.Id;
            _guestShown.Add(id);
            Vector3 to = shown.Position.ToGodot();
            if (!_views.TryGetRobot(id, out Robot? robot))
            {
                ShowGuestRobot(shown);
                _guestPoses[id] = new GuestPose(to, shown.Yaw, to, shown.Yaw);
                continue;
            }

            robot.ShowView(shown);
            Vector3 from = PositionOf(robot);
            float fromYaw = robot.IsInsideTree() ? robot.GlobalRotation.Y : robot.Rotation.Y;
            if (jump || from.DistanceTo(to) > GuestSnapDistance)
            {
                Place(robot, to, shown.Yaw);
                from = to;
                fromYaw = shown.Yaw;
            }

            _guestPoses[id] = new GuestPose(from, fromYaw, to, shown.Yaw);
        }

        CollectNotShown(_views.RobotIds);
        foreach (EntityId id in _guestGone)
        {
            _guestPoses.Remove(id);
            if (_views.RemoveRobot(id, out Robot? robot) && robot != null && GodotObject.IsInstanceValid(robot))
            {
                if (_sides.TryGetValue(robot.Side, out SideState? side))
                {
                    side.UnregisterRobot(robot);
                }

                // A Robot destroyed in sight dies on screen; one that only left sight just goes.
                if (_guestDestroyed.Contains(id))
                {
                    robot.ShowDestroyed();
                }
                else
                {
                    robot.QueueFree();
                }
            }
        }
    }

    /// <summary>Makes a view of the Host's Robot <paramref name="shown"/> on this Guest.</summary>
    internal Robot ShowGuestRobot(RobotView shown)
    {
        RobotType type = DefinitionIds.RobotTypeOf(shown.Definition);
        Vector3 at = shown.Position.ToGodot();
        Node parent = _robotsContainer ?? (Node)this;
        Robot robot = ArenaBuilder.CreateRobotNode(shown.Side, type, at, shown.Yaw, _config, parent);
        robot.Name = $"{shown.Side}_{type}_{shown.Id.Value}";
        robot.SetId(shown.Id);
        robot.ShowView(shown);
        Place(robot, at, shown.Yaw);
        _views.Add(robot);
        _sides[shown.Side].RegisterRobot(robot);
        if (_fogOfWar != null && _fogOfWar.IsInitialized)
        {
            robot.SetVisibleToPlayer(_fogOfWar.IsFullMapRevealEnabled || _fogOfWar.IsEntityVisibleTo(LocalSide, robot) || shown.Side == LocalSide);
        }

        return robot;
    }

    private void ShowGuestBuildings(MatchView view)
    {
        _guestShown.Clear();
        foreach (BuildingView shown in view.Buildings)
        {
            // A remembered enemy building is out of sight: like the Host's own fog, the world hides
            // it (the minimap still draws it from the view).
            if (shown.IsRemembered)
            {
                continue;
            }

            _guestShown.Add(shown.Id);
            ShowGuestBuilding(shown);
        }

        CollectNotShown(_views.BuildingIds);
        foreach (EntityId id in _guestGone)
        {
            HideGuestBuilding(id);
        }
    }

    /// <summary>Draws the Host's building <paramref name="shown"/> on this Guest, making its view the first time.</summary>
    internal Building ShowGuestBuilding(BuildingView shown)
    {
        Building building = GuestBuildingFor(shown);
        building.ShowView(shown);
        return building;
    }

    private Building GuestBuildingFor(BuildingView shown)
    {
        EntityId id = shown.Id;
        if (_views.TryGetBuilding(id, out Building? existing))
        {
            return existing;
        }

        BuildingType type = DefinitionIds.BuildingTypeOf(shown.Definition);
        if (type == BuildingType.HQ
            && _hqs.GetValueOrDefault(shown.Side) is Building sceneHq && GodotObject.IsInstanceValid(sceneHq)
            && IsSceneHqOf(sceneHq, shown))
        {
            // The scene's HQ draws the starting HQ: it comes back into view when scouted.
            sceneHq.Visible = true;
            SetHitBodyEnabled(sceneHq, true);
            sceneHq.SetId(id);
            _views.Add(sceneHq);
            _sides[shown.Side].RegisterBuilding(sceneHq);
            return sceneHq;
        }

        Node parent = _buildingsContainer ?? (Node)this;
        Building building = ArenaBuilder.CreateBuildingNode(
            $"{shown.Side}_{type}_{id.Value}", shown.Position.ToGodot(), shown.Side, type, _config, parent, startUnderConstruction: true);
        building.BecomeRemoteView();
        building.SetId(id);
        _views.Add(building);
        _sides[shown.Side].RegisterBuilding(building);
        return building;
    }

    /// <summary>Takes away the view of the Host's building <paramref name="id"/>; a starting HQ's scene view only hides.</summary>
    internal void HideGuestBuilding(EntityId id)
    {
        if (!_views.RemoveBuilding(id, out Building? building) || building == null || !GodotObject.IsInstanceValid(building))
        {
            return;
        }

        if (_sides.TryGetValue(building.Side, out SideState? side))
        {
            side.UnregisterBuilding(building);
        }

        if (_guestDestroyed.Contains(id))
        {
            building.ShowDestroyed();
            return;
        }

        if (building == _hqs.GetValueOrDefault(building.Side))
        {
            // Keep the scene HQ so it can come back cleanly if scouted again.
            HideSceneHq(building);
            return;
        }

        building.QueueFree();
    }

    /// <summary>Hides a scene HQ the Guest has not seen (or no longer has) in a view from the Host.</summary>
    private static void HideSceneHq(Building hq)
    {
        hq.SetVisibleToPlayer(false);
        hq.Visible = false;
        SetHitBodyEnabled(hq, false);
    }

    private static void SetHitBodyEnabled(Building building, bool enabled)
    {
        if (building.HitBody != null && GodotObject.IsInstanceValid(building.HitBody))
        {
            building.HitBody.CollisionLayer = enabled ? 1u : 0u;
            building.HitBody.CollisionMask = enabled ? 1u : 0u;
        }
    }

    private void ShowGuestDeposits(MatchView view)
    {
        foreach (DepositView shown in view.Deposits)
        {
            ShowGuestDeposit(shown);
        }
    }

    /// <summary>Draws the Host's Deposit <paramref name="shown"/> on this Guest, making its view the first time.</summary>
    internal Deposit ShowGuestDeposit(DepositView shown)
    {
        EntityId id = shown.Id;
        if (_views.TryGetDeposit(id, out Deposit? existing))
        {
            existing.ShowView(shown);
            return existing;
        }

        _depositsContainer ??= CreateGuestDepositsContainer();
        GoodDefinition definition = _config?.GetGoodDefinition(shown.Good.ToGoodType()) ?? Deposit.GetGoodDefinition(shown.Good);
        var deposit = Deposit.Instantiate(shown.Good, definition);
        deposit.Name = $"Deposit_{shown.Good}_{id.Value}";
        deposit.Position = shown.Position.ToGodot();
        deposit.SetId(id);
        _depositsContainer.AddChild(deposit);
        deposit.BecomeRemoteView(shown);
        _views.Add(deposit);
        _deposits.Add(deposit);
        if (_fogOfWar != null && _fogOfWar.IsInitialized)
        {
            _fogOfWar.MarkDepositDiscoveredForLocalPlayer(deposit);
        }

        return deposit;
    }

    private Node3D CreateGuestDepositsContainer()
    {
        Node3D container = new() { Name = "Deposits" };
        AddChild(container);
        return container;
    }

    /// <summary>Plays the moments the Host saw this Guest see, as the Host plays its own; defeats and the end come in their own messages.</summary>
    private void PlayGuestEvents(IReadOnlyList<TickEvent> events)
    {
        foreach (TickEvent tickEvent in events)
        {
            PlayEvent(tickEvent);
        }
    }

    /// <summary>The entities this snapshot's events say were destroyed (not just out of sight now).</summary>
    private void CollectGuestDestroyed(IReadOnlyList<TickEvent> events)
    {
        _guestDestroyed.Clear();
        foreach (TickEvent tickEvent in events)
        {
            if (tickEvent is EntityDestroyed destroyed)
            {
                _guestDestroyed.Add(destroyed.Entity);
            }
        }
    }

    /// <summary>Fills the gone list with the ids in <paramref name="listed"/> the last view did not show.</summary>
    private void CollectNotShown(IEnumerable<EntityId> listed)
    {
        _guestGone.Clear();
        foreach (EntityId id in listed)
        {
            if (!_guestShown.Contains(id))
            {
                _guestGone.Add(id);
            }
        }
    }

    private static void Place(Node3D node, Vector3 position, float yaw)
    {
        if (node.IsInsideTree())
        {
            node.GlobalPosition = position;
            node.GlobalRotation = new Vector3(0f, yaw, 0f);
        }
        else
        {
            node.Position = position;
            node.Rotation = new Vector3(0f, yaw, 0f);
        }
    }
}
