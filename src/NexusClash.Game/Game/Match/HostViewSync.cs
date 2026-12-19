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
/// Robots, buildings and Deposits by entity id. After every tick they reconcile against the match
/// and the local viewer's <see cref="MatchView"/>, making and freeing nodes; Robots draw between
/// the last two ticks every frame. A restore (a new view epoch) resyncs every view.
/// </summary>
internal sealed class HostViewSync
{
    private readonly MatchController _match;
    private readonly MatchViewNodes _nodes;
    private readonly SimulationMatch _simulation;
    private readonly List<Robot> _robotViews = new();
    private int _drawnViewEpoch;

    public HostViewSync(MatchController match, MatchViewNodes nodes, SimulationMatch simulation)
    {
        _match = match;
        _nodes = nodes;
        _simulation = simulation;
        _drawnViewEpoch = simulation.ViewEpoch;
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
            building.Rotation.Y,
            building.IsUnderConstruction);
        building.Bind(_simulation, id);
    }

    /// <summary>Binds <paramref name="deposit"/> to a Deposit the match adds for it, when no match holds it yet.</summary>
    public void Bind(Deposit deposit)
    {
        if (deposit.IsBound)
        {
            return;
        }

        Vector3 position = deposit.IsInsideTree() ? deposit.GlobalPosition : deposit.Position;
        deposit.Bind(_simulation, _simulation.AddDeposit(deposit.ResourceType, position.ToNumerics(), deposit.MaxYield));
    }

    /// <summary>A Robot view left the match outside its death (freed by a test, a restore): its Robot leaves the match too.</summary>
    public void Release(Robot robot)
    {
        if (!robot.IsBound || robot.Simulation != _simulation
            || !_simulation.TryGetRobot(robot.Id, out RobotState state) || !state.IsAlive)
        {
            return;
        }

        _simulation.DamageRobot(robot.Id, state.Hp);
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

    /// <summary>Gives every Robot a factory finished in the tick that closed with <paramref name="events"/> its view.</summary>
    public void ShowProducedRobots(IReadOnlyList<TickEvent> events)
    {
        foreach (TickEvent tickEvent in events)
        {
            if (tickEvent is RobotProduced produced && _simulation.TryGetRobot(produced.Robot, out _))
            {
                ShowProducedRobot(produced.Factory, produced.Robot);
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

    /// <summary>A Robot Factory finished a Robot inside the tick: it gets its view now, and the factory's view hears of it.</summary>
    private void ShowProducedRobot(EntityId factory, EntityId id)
    {
        if (_nodes.Entities.TryGetRobot(id, out _))
        {
            return;
        }

        RobotState state = _simulation.GetRobot(id);
        Robot robot = SpawnRobotView(state);
        if (_match.FogOfWar is { IsInitialized: true } fog)
        {
            SideId local = _match.LocalSide;
            robot.SetVisibleToPlayer(state.Side == local || fog.IsFullMapRevealEnabled || fog.IsEntityVisibleTo(local, robot));
        }

        if (_nodes.Entities.TryGetBuilding(factory, out Building? view) && view.RobotFactory != null)
        {
            view.RobotFactory.NotifyRobotSpawned(robot);
        }
    }

    /// <summary>
    /// Redraws every building view the local viewer sees from the match: construction, Deconstruct
    /// and HP. One out of sight keeps how it was last seen. A view whose building is dead or gone
    /// dies when the viewer saw it destroyed (<paramref name="destroyed"/>), stays while the viewer's
    /// Team still remembers it, and otherwise leaves.
    /// </summary>
    private void DrawBuildings(MatchView? view, HashSet<EntityId> destroyed)
    {
        List<Building> views = new();
        foreach (SideState side in _nodes.Sides.Values)
        {
            views.AddRange(side.Buildings);
        }

        foreach (BuildingState state in _simulation.Buildings)
        {
            // A Construction site an order placed this tick gets its view now.
            if (state.IsAlive && !_nodes.Entities.TryGetBuilding(state.Id, out _))
            {
                SpawnBuildingView(state);
            }
        }

        foreach (Building building in views)
        {
            if (!GodotObject.IsInstanceValid(building) || !building.IsBound || building.IsRemoteView || !building.IsInsideTree())
            {
                continue;
            }

            bool held = _simulation.TryGetBuilding(building.Id, out BuildingState state);
            if (held && state.IsAlive)
            {
                if (view == null || view.Sees(building.Id))
                {
                    building.SyncView(state);
                }
            }
            else if (destroyed.Contains(building.Id))
            {
                building.SyncGone(destroyed: true);
            }
            else if (view == null || !view.TryGetBuilding(building.Id, out _))
            {
                building.SyncGone(destroyed: false);
            }
        }
    }

    /// <summary>
    /// Redraws every Robot view from <paramref name="view"/>: what the local viewer sees, so a Host
    /// draws exactly what a Guest or a Replay of the same Side would. A Robot the viewer cannot see
    /// stays where it was last seen; one the match no longer holds dies when the viewer saw it
    /// destroyed (<paramref name="destroyed"/>), else just leaves.
    /// </summary>
    private void DrawRobots(MatchView? view, HashSet<EntityId> destroyed)
    {
        foreach (Robot robot in CollectRobotViews())
        {
            if (view != null && view.TryGetRobot(robot.Id, out RobotView shown))
            {
                robot.DrawView(shown);
            }
            else if (_simulation.TryGetRobot(robot.Id, out RobotState state) && state.IsAlive)
            {
                continue;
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
    /// Brings the Robot and building nodes in line with the match after a restore: a node whose
    /// entity the match no longer holds alive leaves, every live entity without a node gets one,
    /// and the rest redraw from the match.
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

        foreach (BuildingState state in _simulation.Buildings)
        {
            if (!state.IsAlive)
            {
                continue;
            }

            if (!_nodes.Entities.TryGetBuilding(state.Id, out Building? building))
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

            if (!_nodes.Entities.TryGetRobot(state.Id, out Robot? robot))
            {
                robot = SpawnRobotView(state);
            }

            robot.RedrawAfterRestore(state);
        }

        foreach (SideState side in _nodes.Sides.Values)
        {
            side.SortById();
        }
    }

    /// <summary>The Robot and building nodes whose entity the match no longer holds alive, or holds as another kind.</summary>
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

            foreach (Building building in side.Buildings)
            {
                if (!GodotObject.IsInstanceValid(building) || building.IsRemoteView)
                {
                    continue;
                }

                if (!building.IsAlive || !_simulation.TryGetBuilding(building.Id, out BuildingState state) || !state.IsAlive
                    || state.Definition != DefinitionIds.Of(building.Type))
                {
                    gone.Add(building);
                }
            }
        }

        return gone;
    }

    /// <summary>A new node drawing Robot <paramref name="state"/>, listed and registered with its Side.</summary>
    public Robot SpawnRobotView(RobotState state)
    {
        RobotType type = DefinitionIds.RobotTypeOf(state.Definition);
        Robot robot = ArenaBuilder.CreateRobotNode(state.Side, type, state.Position.ToGodot(), state.Yaw, _match.Config, _nodes.RobotParent);
        robot.Name = $"{state.Side}_{type}_{state.Id.Value}";
        _match.KeepOnGround(robot);
        robot.Bind(_simulation, state.Id);
        _nodes.Add(robot);
        return robot;
    }

    /// <summary>A new node drawing building <paramref name="state"/>, listed and registered with its Side.</summary>
    private Building SpawnBuildingView(BuildingState state)
    {
        BuildingType type = DefinitionIds.BuildingTypeOf(state.Definition);
        Building building = ArenaBuilder.CreateBuildingNode(
            $"{state.Side}_{type}_{state.Id.Value}",
            state.Position.ToGodot(),
            state.Side,
            type,
            _match.Config,
            _nodes.BuildingParent,
            startUnderConstruction: state.IsUnderConstruction);
        building.Bind(_simulation, state.Id);
        _nodes.Add(building);
        if (type == BuildingType.HQ)
        {
            RegisterHq(building);
        }

        return building;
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
