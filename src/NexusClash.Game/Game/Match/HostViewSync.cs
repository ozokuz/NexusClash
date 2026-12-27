using System.Collections.Generic;
using Godot;
using NexusClash.Data;
using NexusClash.Entities;
using NexusClash.Entities.Buildings;
using NexusClash.Entities.Deposits;
using NexusClash.Entities.Units;
using NexusClash.Simulation;
using NexusClash.Simulation.Buildings;
using NexusClash.Simulation.Goods;
using NexusClash.Simulation.Matches;
using NexusClash.Simulation.Units;
using NexusClash.Simulation.Views;
using NexusClash.World;
using SimulationMatch = NexusClash.Simulation.Matches.Match;

namespace NexusClash.Match;

/// <summary>
/// The views of a match that runs here (Solo, the LAN Host, a Replay): nodes bound to the match's
/// Units, buildings and Deposits by entity id. After the last tick of a frame, and after a change between ticks,
/// they reconcile against the local viewer's <see cref="MatchView"/>, making and freeing nodes
/// through the same <see cref="BuildingViewSync"/> and <see cref="UnitViewSync"/> a LAN Guest uses:
/// a Unit has a node exactly while the view shows it, however the match made it (a factory, the
/// debug menu, a restore), so the Host's scene tree holds no Unit its viewer can't see. Units draw between the last two ticks every frame. A restore (a new view
/// epoch) resyncs every view.
/// </summary>
internal sealed class HostViewSync
{
    private readonly MatchController _match;
    private readonly MatchViewNodes _nodes;
    private readonly SimulationMatch _simulation;
    private readonly List<Unit> _unitViews = new();
    private readonly BuildingViewSync _buildings;
    private readonly UnitViewSync _units;
    private int _drawnViewEpoch;
    /// <summary>What the local viewer saw destroyed since the views were last drawn.</summary>
    private HashSet<EntityId> _deaths = new();

    public HostViewSync(MatchController match, MatchViewNodes nodes, SimulationMatch simulation)
    {
        _match = match;
        _nodes = nodes;
        _simulation = simulation;
        _drawnViewEpoch = simulation.ViewEpoch;
        _buildings = new BuildingViewSync(match, nodes, AdoptBuilding);
        _units = new UnitViewSync(match, nodes);
    }

    /// <summary>Binds <paramref name="unit"/> to a Unit the match adds for it where the node stands.</summary>
    public void Bind(Unit unit)
    {
        if (unit.IsBound || unit.IsRemoteView)
        {
            return;
        }

        Vector3 position = unit.IsInsideTree() ? unit.GlobalPosition : unit.Position;
        EntityId id = _simulation.SpawnUnit(unit.Side, unit.Type, position.ToNumerics(), unit.Rotation.Y);
        unit.Bind(_simulation, id);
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
        if (building.IsHq && !startingHq.IsNone
            && (!_nodes.Entities.TryGetBuilding(startingHq, out Building? drawn) || drawn == building)
            && _nodes.SceneHqs.GetValueOrDefault(building.Side) == building)
        {
            building.Bind(_simulation, startingHq);
            return;
        }

        Vector3 position = building.IsInsideTree() ? building.GlobalPosition : building.Position;
        EntityId id = _simulation.AddBuilding(
            building.Side,
            building.Type,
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
        EntityId id = _simulation.AddDeposit(deposit.Good, position.ToNumerics(), deposit.MaxYield);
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

    /// <summary>
    /// Remembers where each Unit is before the tick, so frames can draw between the last two ticks:
    /// where its node stands, or in the match when <paramref name="hasUndrawnTicks"/> has left the nodes behind.
    /// </summary>
    public void BeginTick(bool hasUndrawnTicks)
    {
        foreach (Unit unit in _nodes.AllUnits())
        {
            if (!unit.IsBound || unit.IsRemoteView)
            {
                continue;
            }

            if (!hasUndrawnTicks)
            {
                unit.Mover?.BeginTick();
            }
            else if (_simulation.TryGetUnit(unit.Id, out UnitState state))
            {
                unit.Mover?.BeginTick(state.Position.ToGodot(), state.Yaw);
            }
        }
    }

    /// <summary>True when a Unit or building in <paramref name="sight"/>, or in the whole match for a Spectator (null), has no node yet.</summary>
    public bool LacksNodes(MatchView? sight)
    {
        if (sight != null)
        {
            foreach (UnitView unit in sight.Units)
            {
                if (!_nodes.Entities.TryGetUnit(unit.Id, out _))
                {
                    return true;
                }
            }

            foreach (BuildingView building in sight.Buildings)
            {
                if (!building.IsRemembered && !_nodes.Entities.TryGetBuilding(building.Id, out _))
                {
                    return true;
                }
            }

            return false;
        }

        foreach (UnitState unit in _simulation.Units)
        {
            if (unit.IsAlive && !_nodes.Entities.TryGetUnit(unit.Id, out _))
            {
                return true;
            }
        }

        foreach (BuildingState building in _simulation.Buildings)
        {
            if (building.IsAlive && !_nodes.Entities.TryGetBuilding(building.Id, out _))
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>Tells each Production building that finished a Unit in the tick that closed with <paramref name="events"/> of the Unit's node, once it has one.</summary>
    public void NotifyProducedUnits(IReadOnlyList<TickEvent> events)
    {
        foreach (TickEvent tickEvent in events)
        {
            if (tickEvent is UnitProduced produced
                && _nodes.Entities.TryGetUnit(produced.Unit, out Unit? unit)
                && _nodes.Entities.TryGetBuilding(produced.Factory, out Building? factory)
                && factory.ProductionBuilding != null)
            {
                factory.ProductionBuilding.NotifyUnitSpawned(unit);
            }
        }
    }

    /// <summary>
    /// Keeps the deaths among <paramref name="seen"/>, a tick's events the local viewer saw, for the
    /// next time the views draw: only an entity they destroy dies on screen; one destroyed out of
    /// sight just goes, or stays as its Team remembers it.
    /// </summary>
    public void NoteDeaths(IEnumerable<TickEvent> seen)
    {
        foreach (TickEvent tickEvent in seen)
        {
            if (tickEvent is EntityDestroyed gone)
            {
                _deaths.Add(gone.Entity);
            }
        }
    }

    /// <summary>
    /// Redraws every view after a change made between ticks, outside any tick's events: an entity
    /// staging destroyed dies on screen when the local viewer saw it in <paramref name="before"/>.
    /// </summary>
    public void DrawStaged(MatchView? before, MatchView? view, bool effectsSuppressed)
    {
        if (!effectsSuppressed)
        {
            foreach (SideState side in _nodes.Sides.Values)
            {
                CollectStagedDeaths(side.Units, before);
                CollectStagedDeaths(side.Buildings, before);
            }
        }

        DrawEntities(view);
    }

    /// <summary>Redraws the buildings and Units as <paramref name="view"/> shows them, with the deaths noted since the last time.</summary>
    public void DrawEntities(MatchView? view)
    {
        HashSet<EntityId> destroyed = _deaths;
        _deaths = new HashSet<EntityId>();
        DrawBuildings(view, destroyed);
        DrawUnits(view, destroyed);
    }

    /// <summary>Adds the bound views among <paramref name="views"/> whose entity is dead or gone and which <paramref name="before"/> saw.</summary>
    private void CollectStagedDeaths<T>(IEnumerable<T> views, MatchView? before)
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
                Unit => _simulation.TryGetUnit(entity.Id, out UnitState unit) && unit.IsAlive,
                Building => _simulation.TryGetBuilding(entity.Id, out BuildingState building) && building.IsAlive,
                _ => true,
            };
            if (!alive)
            {
                _deaths.Add(entity.Id);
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

    /// <summary>Draws the Deposits, buildings and Units as <paramref name="view"/> shows them, after a change outside any tick.</summary>
    public void DrawView(MatchView? view)
    {
        DrawDeposits(view);
        DrawEntities(view);
    }

    /// <summary>A node the view made for building <paramref name="shown"/> draws the match's building: it binds to it.</summary>
    private void AdoptBuilding(Building building, BuildingView shown)
    {
        building.Bind(_simulation, shown.Id);
        if (building.IsHq)
        {
            RegisterHq(building);
        }
    }

    /// <summary>
    /// Makes, redraws and frees the Unit nodes from <paramref name="view"/> alone, as a LAN Guest
    /// does: a Unit the viewer sees has a node drawn as the view shows it, and one it does not see
    /// has none. A node whose Unit leaves the view dies when the viewer saw it destroyed
    /// (<paramref name="destroyed"/>), else just goes; a Unit the viewer has never seen never gets one.
    /// </summary>
    private void DrawUnits(MatchView? view, HashSet<EntityId> destroyed)
    {
        if (view == null)
        {
            return;
        }

        foreach (Unit unit in CollectUnitViews())
        {
            // A Unit that changed job while no view was drawn gets a new node as what it is now.
            if (view.TryGetUnit(unit.Id, out UnitView shown) && shown.Definition == unit.Type)
            {
                unit.DrawView(shown);
            }
            else if (destroyed.Contains(unit.Id))
            {
                unit.SyncRemoved();
            }
            else
            {
                unit.SyncLeft();
            }
        }

        foreach (UnitView shown in view.Units)
        {
            if (_nodes.Entities.TryGetUnit(shown.Id, out _))
            {
                continue;
            }

            Unit unit = _units.Make(shown.Id, shown.Side, shown.Definition, shown.Position.ToGodot(), shown.Yaw, made =>
            {
                _match.KeepOnGround(made);
                made.Bind(_simulation, shown.Id);
            });
            unit.DrawView(shown);
        }
    }

    /// <summary>Draws every Unit <paramref name="fraction"/> of the way from the tick before to the last.</summary>
    public void Interpolate(float fraction)
    {
        foreach (Unit unit in _nodes.AllUnits())
        {
            if (!unit.IsRemoteView)
            {
                unit.Mover?.InterpolateDrawing(fraction);
            }
        }
    }

    /// <summary>
    /// Brings the Deposit views in line with the match: redraws each by entity id, and after a
    /// restore (a new view epoch) also spawns views the match holds but no node draws and frees
    /// views of Deposits the match no longer holds.
    /// </summary>
    /// <param name="view">What the local viewer sees and remembers of them; one it hasn't found, or all without a view, draw from the match.</param>
    public void DrawDeposits(MatchView? view)
    {
        if (_drawnViewEpoch != _simulation.ViewEpoch)
        {
            _drawnViewEpoch = _simulation.ViewEpoch;
            ResyncDeposits();
        }

        SpawnPlanted(view);
        foreach (Deposit deposit in _nodes.Deposits)
        {
            if (!deposit.IsBound || !GodotObject.IsInstanceValid(deposit))
            {
                continue;
            }

            if (view != null && view.TryGetDeposit(deposit.Id, out DepositView shown))
            {
                deposit.ShowView(shown);
            }
            else
            {
                deposit.SyncView();
            }
        }
    }

    /// <summary>Makes the nodes of those that were planted during play, once the local viewer knows of them.</summary>
    private void SpawnPlanted(MatchView? view)
    {
        if (view == null || _nodes.DepositsContainer == null || _simulation.Deposits.Count == _nodes.Deposits.Count)
        {
            return;
        }

        foreach (DepositView shown in view.Deposits)
        {
            if (!_nodes.Entities.TryGetDeposit(shown.Id, out _) && _simulation.TryGetDeposit(shown.Id, out DepositState state))
            {
                _match.RegisterDeposit(DepositSpawner.SpawnView(_simulation, state, _match.Config, _nodes.DepositsContainer, _match.Map));
            }
        }
    }

    /// <summary>One that was planted goes and comes back with the next view, as who watches may not know of it.</summary>
    private static bool IsPlanted(DepositState state) => state.Youth is DepositYouth.Planted or DepositYouth.PlantedAndGrown;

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

            if (_simulation.TryGetDeposit(deposit.Id, out DepositState state) && !IsPlanted(state) && GodotObject.IsInstanceValid(deposit))
            {
                drawn.Add(deposit.Id);
                continue;
            }

            deposits.RemoveAt(i);
            _nodes.Entities.Remove(deposit);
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
            if (!drawn.Contains(state.Id) && !IsPlanted(state))
            {
                _match.RegisterDeposit(DepositSpawner.SpawnView(_simulation, state, _match.Config, _nodes.DepositsContainer, _match.Map));
            }
        }
    }

    /// <summary>
    /// Brings the Unit nodes in line with the match after a restore: a node whose entity the match
    /// no longer holds alive leaves, and the rest redraw from the match. Units without a node get
    /// one, and buildings follow, with the next view (<see cref="DrawView(MatchView?)"/>).
    /// </summary>
    public void ResyncAfterRestore()
    {
        _deaths.Clear();
        DrawDeposits(null);
        foreach (SideEntity entity in CollectViewsGone())
        {
            _nodes.Entities.Remove(entity);
            _nodes.Sides[entity.Side].Unlist(entity);
            entity.GetParent()?.RemoveChild(entity);
            entity.QueueFree();
        }

        foreach (UnitState state in _simulation.Units)
        {
            if (state.IsAlive && _nodes.Entities.TryGetUnit(state.Id, out Unit? unit))
            {
                unit.RedrawAfterRestore(state);
            }
        }

        foreach (SideState side in _nodes.Sides.Values)
        {
            side.SortById();
        }
    }

    /// <summary>The Unit nodes whose entity the match no longer holds alive, or holds as another kind.</summary>
    private List<SideEntity> CollectViewsGone()
    {
        List<SideEntity> gone = new();
        foreach (SideState side in _nodes.Sides.Values)
        {
            foreach (Unit unit in side.Units)
            {
                if (!GodotObject.IsInstanceValid(unit) || unit.IsRemoteView)
                {
                    continue;
                }

                if (!unit.IsAlive || !_simulation.TryGetUnit(unit.Id, out UnitState state) || !state.IsAlive
                    || state.Definition != unit.Type)
                {
                    gone.Add(unit);
                }
            }
        }

        return gone;
    }

    /// <summary>Every live, bound Unit view, in entity-id order.</summary>
    private List<Unit> CollectUnitViews()
    {
        _unitViews.Clear();
        foreach (Unit unit in _nodes.AllUnits())
        {
            if (unit.IsBound && !unit.IsRemoteView)
            {
                _unitViews.Add(unit);
            }
        }

        _unitViews.Sort(static (a, b) => a.Id.CompareTo(b.Id));
        return _unitViews;
    }
}
