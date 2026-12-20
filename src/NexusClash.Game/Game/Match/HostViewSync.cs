using System.Collections.Generic;
using Godot;
using NexusClash.Data;
using NexusClash.Entities;
using NexusClash.Entities.Buildings;
using NexusClash.Entities.Deposits;
using NexusClash.Entities.Robots;
using NexusClash.Simulation;
using NexusClash.Simulation.Buildings;
using NexusClash.Simulation.Goods;
using NexusClash.Simulation.Matches;
using NexusClash.Simulation.Robots;
using NexusClash.Simulation.Views;
using NexusClash.World;
using SimulationMatch = NexusClash.Simulation.Matches.Match;

namespace NexusClash.Match;

/// <summary>
/// The views of a match that runs here (Solo, the LAN Host, a Replay): nodes bound to the match's
/// Robots, buildings and Deposits by entity id. After every tick, and after a change between ticks,
/// they reconcile against the local viewer's <see cref="MatchView"/>, making and freeing nodes
/// through the same <see cref="BuildingViewSync"/> and <see cref="RobotViewSync"/> a LAN Guest uses:
/// a Robot has a node exactly while the view shows it, however the match made it (a factory, the
/// debug menu, a restore), so the Host's scene tree holds no Robot its viewer can't see. Robots draw between the last two ticks every frame. A restore (a new view
/// epoch) resyncs every view.
/// </summary>
internal sealed class HostViewSync
{
    private readonly MatchController _match;
    private readonly MatchViewNodes _nodes;
    private readonly SimulationMatch _simulation;
    private readonly List<Robot> _robotViews = new();
    private readonly BuildingViewSync _buildings;
    private readonly RobotViewSync _robots;
    private int _drawnViewEpoch;

    public HostViewSync(MatchController match, MatchViewNodes nodes, SimulationMatch simulation)
    {
        _match = match;
        _nodes = nodes;
        _simulation = simulation;
        _drawnViewEpoch = simulation.ViewEpoch;
        _buildings = new BuildingViewSync(match, nodes, AdoptBuilding);
        _robots = new RobotViewSync(match, nodes);
    }

    /// <summary>Binds <paramref name="robot"/> to a Robot the match adds for it where the node stands.</summary>
    public void Bind(Robot robot)
    {
        if (robot.IsBound || robot.IsRemoteView)
        {
            return;
        }

        Vector3 position = robot.IsInsideTree() ? robot.GlobalPosition : robot.Position;
        EntityId id = _simulation.SpawnRobot(robot.Side, DefinitionIds.Of(robot.Type), position.ToNumerics(), robot.Rotation.Y);
        robot.Bind(_simulation, id);
    }

    /// <summary>
    /// Binds <paramref name="building"/> to the match: to the Side's starting HQ when it is that
    /// HQ's scene node, else to a building added for it (tests and a Map-less match stage them so).
    /// </summary>
    public void Bind(Building building)
    {
        if (building.IsBound || building.IsRemoteView)
        {
            return;
        }

        EntityId startingHq = _simulation.StartingHqOf(building.Side);
        if (building.Type == BuildingType.HQ && !startingHq.IsNone
            && (!_nodes.Entities.TryGetBuilding(startingHq, out Building? drawn) || drawn == building)
            && _nodes.SceneHqs.GetValueOrDefault(building.Side) == building)
        {
            building.Bind(_simulation, startingHq);
            return;
        }

        Vector3 position = building.IsInsideTree() ? building.GlobalPosition : building.Position;
        EntityId id = _simulation.AddBuilding(
            building.Side,
            DefinitionIds.Of(building.Type),
            position.ToNumerics(),
            BuildRotations.Nearest(building.Rotation.Y),
            building.IsUnderConstruction);
        // The match stands it on the Build grid (ADR 0014): the node draws it where it stands.
        BuildingState added = _simulation.GetBuilding(id);
        Vector3 standing = added.Position.ToGodot();
        if (building.IsInsideTree())
        {
            building.GlobalPosition = standing;
            building.GlobalRotation = new Vector3(0f, added.Yaw, 0f);
        }
        else
        {
            building.Position = standing;
            building.Rotation = new Vector3(0f, added.Yaw, 0f);
        }

        building.Bind(_simulation, id);
    }

    /// <summary>
    /// Binds <paramref name="deposit"/> to a Deposit the match adds for it, when no match holds it
    /// yet, and moves it onto the Build grid spot the match snapped it to.
    /// </summary>
    public void Bind(Deposit deposit)
    {
        if (deposit.IsBound)
        {
            return;
        }

        bool inTree = deposit.IsInsideTree();
        Vector3 position = inTree ? deposit.GlobalPosition : deposit.Position;
        EntityId id = _simulation.AddDeposit(deposit.ResourceType, position.ToNumerics(), deposit.MaxYield);
        Vector3 snapped = _simulation.GetDeposit(id).Position.ToGodot();
        if (inTree)
        {
            deposit.GlobalPosition = snapped;
        }
        else
        {
            deposit.Position = snapped;
        }

        deposit.Bind(_simulation, id);
    }

    /// <summary>
    /// Registers an HQ view: the starting HQ (the match's starting HQ id) becomes its Side's scene
    /// HQ, which <see cref="MatchController.GetHq"/> returns.
    /// </summary>
    public void RegisterHq(Building hq)
    {
        if (hq.Id == _simulation.StartingHqOf(hq.Side))
        {
            _nodes.SceneHqs[hq.Side] = hq;
        }
    }

    /// <summary>Remembers where each Robot is drawn before the tick, so frames can draw between the last two ticks.</summary>
    public void BeginTick()
    {
        foreach (Robot robot in CollectRobotViews())
        {
            robot.Mover?.BeginTick();
        }
    }

    /// <summary>Tells each Robot Factory that finished a Robot in the tick that closed with <paramref name="events"/> of the Robot's node, once it has one.</summary>
    public void NotifyProducedRobots(IReadOnlyList<TickEvent> events)
    {
        foreach (TickEvent tickEvent in events)
        {
            if (tickEvent is RobotProduced produced
                && _nodes.Entities.TryGetRobot(produced.Robot, out Robot? robot)
                && _nodes.Entities.TryGetBuilding(produced.Factory, out Building? factory)
                && factory.RobotFactory != null)
            {
                factory.RobotFactory.NotifyRobotSpawned(robot);
            }
        }
    }

    /// <summary>
    /// Redraws every view where the tick left the match, as <paramref name="view"/> shows it.
    /// <paramref name="seen"/> are the tick's events the local viewer saw: only an entity they
    /// destroy dies on screen; one destroyed out of sight just goes, or stays as its Team remembers it.
    /// </summary>
    public void DrawTick(IEnumerable<TickEvent> seen, MatchView? view, bool effectsSuppressed)
    {
        HashSet<EntityId> destroyed = new();
        if (!effectsSuppressed)
        {
            foreach (TickEvent tickEvent in seen)
            {
                if (tickEvent is EntityDestroyed gone)
                {
                    destroyed.Add(gone.Entity);
                }
            }
        }

        Draw(view, destroyed);
    }

    /// <summary>
    /// Redraws every view after a change made between ticks, outside any tick's events: an entity
    /// staging destroyed dies on screen when the local viewer saw it in <paramref name="before"/>.
    /// </summary>
    public void DrawStaged(MatchView? before, MatchView? view, bool effectsSuppressed)
    {
        HashSet<EntityId> destroyed = new();
        if (!effectsSuppressed)
        {
            foreach (SideState side in _nodes.Sides.Values)
            {
                CollectStagedDeaths(side.Robots, before, destroyed);
                CollectStagedDeaths(side.Buildings, before, destroyed);
            }
        }

        Draw(view, destroyed);
    }

    private void Draw(MatchView? view, HashSet<EntityId> destroyed)
    {
        DrawBuildings(view, destroyed);
        DrawRobots(view, destroyed);
    }

    /// <summary>Adds the bound views among <paramref name="views"/> whose entity is dead or gone and which <paramref name="before"/> saw.</summary>
    private void CollectStagedDeaths<T>(IEnumerable<T> views, MatchView? before, HashSet<EntityId> destroyed)
        where T : SideEntity
    {
        foreach (T entity in views)
        {
            if (!GodotObject.IsInstanceValid(entity) || entity.Id.IsNone || (before != null && !before.Sees(entity.Id)))
            {
                continue;
            }

            bool alive = entity switch
            {
                Robot => _simulation.TryGetRobot(entity.Id, out RobotState robot) && robot.IsAlive,
                Building => _simulation.TryGetBuilding(entity.Id, out BuildingState building) && building.IsAlive,
                _ => true,
            };
            if (!alive)
            {
                destroyed.Add(entity.Id);
            }
        }
    }

    /// <summary>
    /// Draws the buildings as <paramref name="view"/> shows them, as a Guest or a Replay of the same
    /// viewer would (<see cref="BuildingViewSync"/>); one the viewer saw destroyed (<paramref name="destroyed"/>) dies.
    /// </summary>
    private void DrawBuildings(MatchView? view, HashSet<EntityId> destroyed)
    {
        if (view != null)
        {
            _buildings.Show(view, destroyed);
        }
    }

    /// <summary>Draws the buildings and Robots as <paramref name="view"/> shows them, outside any tick and its deaths.</summary>
    public void DrawView(MatchView? view) => Draw(view, new HashSet<EntityId>());

    /// <summary>A node the view made for building <paramref name="shown"/> draws the match's building: it binds to it.</summary>
    private void AdoptBuilding(Building building, BuildingView shown)
    {
        building.Bind(_simulation, shown.Id);
        if (building.Type == BuildingType.HQ)
        {
            RegisterHq(building);
        }
    }

    /// <summary>
    /// Makes, redraws and frees the Robot nodes from <paramref name="view"/> alone, as a LAN Guest
    /// does: a Robot the viewer sees has a node drawn as the view shows it, and one it does not see
    /// has none. A node whose Robot leaves the view dies when the viewer saw it destroyed
    /// (<paramref name="destroyed"/>), else just goes; a Robot the viewer has never seen never gets one.
    /// </summary>
    private void DrawRobots(MatchView? view, HashSet<EntityId> destroyed)
    {
        if (view == null)
        {
            return;
        }

        foreach (Robot robot in CollectRobotViews())
        {
            if (view.TryGetRobot(robot.Id, out RobotView shown))
            {
                robot.DrawView(shown);
            }
            else if (destroyed.Contains(robot.Id))
            {
                robot.SyncRemoved();
            }
            else
            {
                robot.SyncLeft();
            }
        }

        foreach (RobotView shown in view.Robots)
        {
            if (_nodes.Entities.TryGetRobot(shown.Id, out _))
            {
                continue;
            }

            Robot robot = _robots.Make(shown.Id, shown.Side, shown.Definition, shown.Position.ToGodot(), shown.Yaw, made =>
            {
                _match.KeepOnGround(made);
                made.Bind(_simulation, shown.Id);
            });
            robot.DrawView(shown);
        }
    }

    /// <summary>Draws every Robot <paramref name="fraction"/> of the way from the tick before to the last.</summary>
    public void Interpolate(float fraction)
    {
        foreach (Robot robot in _nodes.AllRobots())
        {
            if (!robot.IsRemoteView)
            {
                robot.Mover?.InterpolateDrawing(fraction);
            }
        }
    }

    /// <summary>
    /// Brings the Deposit views in line with the match: redraws each by entity id, and after a
    /// restore (a new view epoch) also spawns views the match holds but no node draws and frees
    /// views of Deposits the match no longer holds.
    /// </summary>
    public void DrawDeposits()
    {
        if (_drawnViewEpoch != _simulation.ViewEpoch)
        {
            _drawnViewEpoch = _simulation.ViewEpoch;
            ResyncDeposits();
        }

        foreach (Deposit deposit in _nodes.Deposits)
        {
            if (deposit.IsBound && GodotObject.IsInstanceValid(deposit))
            {
                deposit.SyncView();
            }
        }
    }

    private void ResyncDeposits()
    {
        HashSet<EntityId> drawn = new();
        List<Deposit> deposits = _nodes.Deposits;
        for (int i = deposits.Count - 1; i >= 0; i--)
        {
            Deposit deposit = deposits[i];
            if (!deposit.IsBound)
            {
                continue;
            }

            if (_simulation.TryGetDeposit(deposit.Id, out _) && GodotObject.IsInstanceValid(deposit))
            {
                drawn.Add(deposit.Id);
                continue;
            }

            deposits.RemoveAt(i);
            if (GodotObject.IsInstanceValid(deposit))
            {
                deposit.GetParent()?.RemoveChild(deposit);
                deposit.QueueFree();
            }
        }

        if (_nodes.DepositsContainer == null)
        {
            return;
        }

        foreach (DepositState state in _simulation.Deposits)
        {
            if (!drawn.Contains(state.Id))
            {
                _match.RegisterDeposit(DepositSpawner.SpawnView(_simulation, state, _match.Config, _nodes.DepositsContainer));
            }
        }
    }

    /// <summary>
    /// Brings the Robot nodes in line with the match after a restore: a node whose entity the match
    /// no longer holds alive leaves, and the rest redraw from the match. Robots without a node get
    /// one, and buildings follow, with the next view (<see cref="DrawView(MatchView?)"/>).
    /// </summary>
    public void ResyncAfterRestore()
    {
        DrawDeposits();
        foreach (SideEntity entity in CollectViewsGone())
        {
            _nodes.Entities.Remove(entity);
            _nodes.Sides[entity.Side].Unlist(entity);
            entity.GetParent()?.RemoveChild(entity);
            entity.QueueFree();
        }

        foreach (RobotState state in _simulation.Robots)
        {
            if (state.IsAlive && _nodes.Entities.TryGetRobot(state.Id, out Robot? robot))
            {
                robot.RedrawAfterRestore(state);
            }
        }

        foreach (SideState side in _nodes.Sides.Values)
        {
            side.SortById();
        }
    }

    /// <summary>The Robot nodes whose entity the match no longer holds alive, or holds as another kind.</summary>
    private List<SideEntity> CollectViewsGone()
    {
        List<SideEntity> gone = new();
        foreach (SideState side in _nodes.Sides.Values)
        {
            foreach (Robot robot in side.Robots)
            {
                if (!GodotObject.IsInstanceValid(robot) || robot.IsRemoteView)
                {
                    continue;
                }

                if (!robot.IsAlive || !_simulation.TryGetRobot(robot.Id, out RobotState state) || !state.IsAlive
                    || state.Definition != DefinitionIds.Of(robot.Type))
                {
                    gone.Add(robot);
                }
            }
        }

        return gone;
    }

    /// <summary>Every live, bound Robot view, in entity-id order.</summary>
    private List<Robot> CollectRobotViews()
    {
        _robotViews.Clear();
        foreach (Robot robot in _nodes.AllRobots())
        {
            if (robot.IsBound && !robot.IsRemoteView)
            {
                _robotViews.Add(robot);
            }
        }

        _robotViews.Sort(static (a, b) => a.Id.CompareTo(b.Id));
        return _robotViews;
    }
}
