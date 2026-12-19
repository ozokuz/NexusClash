using System.Collections.Generic;
using Godot;
using NexusClash.Data;
using NexusClash.Entities.Buildings;
using NexusClash.Entities.Deposits;
using NexusClash.Entities.Robots;
using NexusClash.Simulation;
using NexusClash.Simulation.Fog;
using NexusClash.Simulation.Goods;
using NexusClash.Simulation.Matches;
using NexusClash.Simulation.Net;
using NexusClash.Simulation.Views;
using NexusClash.Systems.Goods;
using NexusClash.World;

namespace NexusClash.Match;

/// <summary>
/// The LAN Guest's views (ADR 0001): no simulation runs here. The Host sends the Guest's
/// <see cref="MatchView"/> and the tick's filtered events after each tick (<see cref="MatchSnapshot"/>);
/// <see cref="Show"/> reconciles the views against that view by entity id, making and freeing nodes,
/// and each Robot slides from where it was drawn to where the view puts it over one tick, or jumps
/// there when it moved too far or the match was restored (a new view epoch).
/// </summary>
internal sealed class GuestViewSync
{
    /// <summary>How far from a Side's scene HQ a Host HQ may stand and still be drawn by it.</summary>
    private const float SceneHqMatchDistance = 0.5f;

    private readonly MatchController _match;
    private readonly MatchViewNodes _nodes;
    private readonly Dictionary<EntityId, GuestPose> _poses = new();
    private readonly HashSet<EntityId> _shown = new();
    private readonly List<EntityId> _gone = new();
    private readonly HashSet<EntityId> _destroyed = new();
    private ulong _viewArrivedMsec;
    private int _epoch = int.MinValue;
    private long _viewTick = long.MinValue;
    private ViewFog? _fog;
    private readonly Dictionary<SideId, ViewFog> _spectatedFogs = new();
    private float _viewSpanSeconds = TickRate.TickSeconds;

    /// <summary>Where a Robot stood in the snapshot before the newest, and where it stands in the newest.</summary>
    private readonly record struct GuestPose(Vector3 From, float FromYaw, Vector3 To, float ToYaw);

    public GuestViewSync(MatchController match, MatchViewNodes nodes)
    {
        _match = match;
        _nodes = nodes;
    }

    /// <summary>
    /// Starts the Guest's views: its Team's scene HQs draw at once, the other scene HQs hide until a
    /// view from the Host shows them. No scene HQ is bound to a match: each takes the Host's id from
    /// the first view that shows it.
    /// </summary>
    public void Start()
    {
        _poses.Clear();
        _epoch = int.MinValue;
        _viewTick = long.MinValue;
        _fog = null;
        _spectatedFogs.Clear();
        foreach (SideId side in _match.Sides)
        {
            _nodes.Sides[side] = new SideState(side);
        }

        foreach (SideId side in _match.Sides)
        {
            if (_nodes.SceneHqs.GetValueOrDefault(side) is not Building hq)
            {
                continue;
            }

            hq.BecomeRemoteView();
            hq.SetId(EntityId.None);
            hq.ConfigureBuilding(side, BuildingType.HQ, hq.FootprintSize, _match.Config);
            if (_match.HoldsSeat && _match.AreAllies(side, _match.LocalSide))
            {
                _nodes.Sides[side].RegisterBuilding(hq);
            }
            else
            {
                HideSceneHq(hq);
            }
        }

        _nodes.Deposits.Clear();
    }

    /// <summary>
    /// Draws <paramref name="view"/> (the Host's view with its Team fog, <see cref="WithFog"/>) and
    /// the tick's <paramref name="events"/>. The views read what they show from
    /// <see cref="MatchController.LastView"/>, so it must already be <paramref name="view"/>.
    /// </summary>
    public void Show(MatchView view, IReadOnlyList<TickEvent> events, bool inTree)
    {
        bool sameTick = view.Epoch == _epoch && view.Tick == _viewTick;
        bool jump = view.Epoch != _epoch || view.Tick < _viewTick;
        long previousTick = _viewTick;
        if (!sameTick)
        {
            // A second snapshot of the same tick (after an order) leaves the slide under way alone.
            _viewSpanSeconds = jump ? TickRate.TickSeconds : (view.Tick - previousTick) * TickRate.TickSeconds;
            _viewArrivedMsec = Time.GetTicksMsec();
        }

        _epoch = view.Epoch;
        _viewTick = view.Tick;

        CollectDestroyed(events);
        ShowBuildings(view);
        ShowRobots(view, previousTick, sameTick, jump || !inTree);
        _nodes.ShowReservations(view);
        ShowDeposits(view);
    }

    /// <summary>
    /// <paramref name="view"/> with its viewer's Team fog, which the wire does not carry: worked out
    /// here from the views the Host sends, with the match's own sight function (<see cref="ViewFog"/>).
    /// </summary>
    public MatchView WithFog(MatchView view)
    {
        if (_match.FogOfWar == null)
        {
            return view;
        }

        if (view.Viewer.Side is not SideId side)
        {
            FollowEveryTeam(view);
            return view;
        }

        if (_fog == null || !_match.AreAllies(_fog.Fog.Sides[0], side))
        {
            _fog = new ViewFog(_match.Format, side, _match.MapSize.ToNumerics(), _match.Map?.Terrain, _match.Definitions!);
        }

        return view with { Fog = _fog.Update(view) };
    }

    /// <summary>
    /// The fog of <paramref name="side"/>'s Team as the views from the Host show it: the Guest's own
    /// Team's, or for a Spectator each Team's; null when no view has shown it.
    /// </summary>
    public TeamFog? TeamFogOf(SideId side)
    {
        if (_fog != null && _match.AreAllies(_fog.Fog.Sides[0], side))
        {
            return _fog.Fog;
        }

        return _spectatedFogs.TryGetValue(_match.AlliesOf(side)[0], out ViewFog? fog) ? fog.Fog : null;
    }

    /// <summary>
    /// A Spectator's view shows every Team's Robots and buildings: each Team's fog is worked out from
    /// it, as a Team's own Guest works out its fog, so the Spectator can watch any Team's view.
    /// </summary>
    private void FollowEveryTeam(MatchView view)
    {
        foreach (SideId side in _match.Sides)
        {
            SideId team = _match.AlliesOf(side)[0];
            if (team != side)
            {
                continue;
            }

            if (!_spectatedFogs.TryGetValue(team, out ViewFog? fog))
            {
                fog = new ViewFog(_match.Format, team, _match.MapSize.ToNumerics(), _match.Map?.Terrain, _match.Definitions!);
                _spectatedFogs[team] = fog;
            }

            fog.Update(view);
        }
    }

    /// <summary>Draws the Guest's Robots by the time since the newest snapshot came.</summary>
    public void Interpolate() => Interpolate((Time.GetTicksMsec() - _viewArrivedMsec) / 1000f);

    /// <summary>
    /// Draws the Guest's Robots between the last two snapshots: from where the one before put them
    /// towards the newest, over the ticks between the two, <paramref name="secondsSinceArrival"/>
    /// after the newest came.
    /// </summary>
    public void Interpolate(float secondsSinceArrival)
    {
        if (_poses.Count == 0)
        {
            return;
        }

        float t = Mathf.Clamp(secondsSinceArrival / _viewSpanSeconds, 0f, 1f);
        foreach (KeyValuePair<EntityId, GuestPose> entry in _poses)
        {
            if (_nodes.Entities.TryGetRobot(entry.Key, out Robot? robot))
            {
                GuestPose pose = entry.Value;
                MatchViewNodes.Place(robot, pose.From.Lerp(pose.To, t), Mathf.LerpAngle(pose.FromYaw, pose.ToYaw, t));
            }
        }
    }

    private void ShowRobots(MatchView view, long previousTick, bool sameTick, bool jump)
    {
        _shown.Clear();
        foreach (RobotView shown in view.Robots)
        {
            EntityId id = shown.Id;
            _shown.Add(id);
            Vector3 to = shown.Position.ToGodot();
            if (!_nodes.Entities.TryGetRobot(id, out Robot? robot))
            {
                ShowRobot(shown);
                _poses[id] = new GuestPose(to, shown.Yaw, to, shown.Yaw);
                continue;
            }

            robot.ShowView(shown);
            // Teleported at or after the snapshot before (which may have been taken before the
            // teleport, in the same tick), or the views resync: no slide from where it was.
            if (jump || shown.TeleportedAtTick >= previousTick || !_poses.TryGetValue(id, out GuestPose last))
            {
                MatchViewNodes.Place(robot, to, shown.Yaw);
                _poses[id] = new GuestPose(to, shown.Yaw, to, shown.Yaw);
                continue;
            }

            _poses[id] = sameTick
                ? last with { To = to, ToYaw = shown.Yaw }
                : new GuestPose(last.To, last.ToYaw, to, shown.Yaw);
        }

        CollectNotShown(_nodes.Entities.RobotIds);
        foreach (EntityId id in _gone)
        {
            _poses.Remove(id);
            if (_nodes.Entities.RemoveRobot(id, out Robot? robot) && GodotObject.IsInstanceValid(robot))
            {
                _nodes.Unregister(robot);

                // A Robot destroyed in sight dies on screen; one that only left sight just goes.
                if (_destroyed.Contains(id))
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
    public Robot ShowRobot(RobotView shown)
    {
        RobotType type = DefinitionIds.RobotTypeOf(shown.Definition);
        Vector3 at = shown.Position.ToGodot();
        Robot robot = ArenaBuilder.CreateRobotNode(shown.Side, type, at, shown.Yaw, _match.Config, _nodes.RobotParent);
        robot.Name = $"{shown.Side}_{type}_{shown.Id.Value}";
        robot.SetId(shown.Id);
        robot.ShowView(shown);
        MatchViewNodes.Place(robot, at, shown.Yaw);
        _nodes.Add(robot);
        if (_match.FogOfWar is { IsInitialized: true } fog)
        {
            SideId local = _match.LocalSide;
            robot.SetVisibleToPlayer(fog.IsFullMapRevealEnabled || fog.IsEntityVisibleTo(local, robot) || shown.Side == local);
        }

        return robot;
    }

    private void ShowBuildings(MatchView view)
    {
        _shown.Clear();
        foreach (BuildingView shown in view.Buildings)
        {
            // A remembered enemy building is out of sight: like the Host's own fog, the world hides
            // it (the minimap still draws it from the view).
            if (shown.IsRemembered)
            {
                continue;
            }

            _shown.Add(shown.Id);
            ShowBuilding(shown);
        }

        CollectNotShown(_nodes.Entities.BuildingIds);
        foreach (EntityId id in _gone)
        {
            HideBuilding(id);
        }
    }

    /// <summary>Draws the Host's building <paramref name="shown"/> on this Guest, making its view the first time.</summary>
    public Building ShowBuilding(BuildingView shown)
    {
        Building building = BuildingFor(shown);
        building.ShowView(shown);
        return building;
    }

    private Building BuildingFor(BuildingView shown)
    {
        EntityId id = shown.Id;
        if (_nodes.Entities.TryGetBuilding(id, out Building? existing))
        {
            return existing;
        }

        BuildingType type = DefinitionIds.BuildingTypeOf(shown.Definition);
        if (type == BuildingType.HQ
            && _nodes.SceneHqs.GetValueOrDefault(shown.Side) is Building sceneHq && GodotObject.IsInstanceValid(sceneHq)
            && IsSceneHqOf(sceneHq, shown))
        {
            // The scene's HQ draws the starting HQ: it comes back into view when scouted.
            sceneHq.Visible = true;
            SetHitBodyEnabled(sceneHq, true);
            sceneHq.SetId(id);
            _nodes.Add(sceneHq);
            return sceneHq;
        }

        Building building = ArenaBuilder.CreateBuildingNode(
            $"{shown.Side}_{type}_{id.Value}", shown.Position.ToGodot(), shown.Side, type, _match.Config, _nodes.BuildingParent, startUnderConstruction: true);
        building.BecomeRemoteView();
        building.SetId(id);
        _nodes.Add(building);
        return building;
    }

    /// <summary>
    /// Whether the Host's HQ <paramref name="shown"/> is the starting HQ <paramref name="sceneHq"/>
    /// draws: the one standing where the Map put the scene HQ. The scene HQ keeps the first id it draws.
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

    /// <summary>Takes away the view of the Host's building <paramref name="id"/>; a starting HQ's scene view only hides.</summary>
    public void HideBuilding(EntityId id)
    {
        if (!_nodes.Entities.RemoveBuilding(id, out Building? building) || !GodotObject.IsInstanceValid(building))
        {
            return;
        }

        _nodes.Unregister(building);
        if (_destroyed.Contains(id))
        {
            building.ShowDestroyed();
            return;
        }

        if (building == _nodes.SceneHqs.GetValueOrDefault(building.Side))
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

    private void ShowDeposits(MatchView view)
    {
        foreach (DepositView shown in view.Deposits)
        {
            ShowDeposit(shown);
        }
    }

    /// <summary>Draws the Host's Deposit <paramref name="shown"/> on this Guest, making its view the first time.</summary>
    public Deposit ShowDeposit(DepositView shown)
    {
        EntityId id = shown.Id;
        if (_nodes.Entities.TryGetDeposit(id, out Deposit? existing))
        {
            existing.ShowView(shown);
            return existing;
        }

        GoodDefinition definition = _match.Config.GetGoodDefinition(shown.Good.ToGoodType()) ?? Deposit.GetGoodDefinition(shown.Good);
        var deposit = Deposit.Instantiate(shown.Good, definition);
        deposit.Name = $"Deposit_{shown.Good}_{id.Value}";
        deposit.Position = shown.Position.ToGodot();
        deposit.SetId(id);
        _nodes.EnsureDepositsContainer().AddChild(deposit);
        deposit.BecomeRemoteView(shown);
        _nodes.Entities.Add(deposit);
        _nodes.Deposits.Add(deposit);
        return deposit;
    }

    /// <summary>The entities this snapshot's events say were destroyed (not just out of sight now).</summary>
    private void CollectDestroyed(IReadOnlyList<TickEvent> events)
    {
        _destroyed.Clear();
        foreach (TickEvent tickEvent in events)
        {
            if (tickEvent is EntityDestroyed destroyed)
            {
                _destroyed.Add(destroyed.Entity);
            }
        }
    }

    /// <summary>Fills the gone list with the ids in <paramref name="listed"/> the last view did not show.</summary>
    private void CollectNotShown(IEnumerable<EntityId> listed)
    {
        _gone.Clear();
        foreach (EntityId id in listed)
        {
            if (!_shown.Contains(id))
            {
                _gone.Add(id);
            }
        }
    }
}
