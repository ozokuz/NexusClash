using System.Collections.Generic;
using Godot;
using NexusClash.Data;
using NexusClash.Entities.Buildings;
using NexusClash.Entities.Deposits;
using NexusClash.Entities.Units;
using NexusClash.Simulation;
using NexusClash.Simulation.Definitions;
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
/// and each Unit slides from where it was drawn to where the view puts it over one tick, or jumps
/// there when it moved too far or the match was restored (a new view epoch).
/// </summary>
internal sealed class GuestViewSync
{
    private readonly MatchController _match;
    private readonly MatchViewNodes _nodes;
    private readonly BuildingViewSync _buildings;
    private readonly UnitViewSync _units;
    private readonly Dictionary<EntityId, GuestPose> _poses = new();
    private readonly HashSet<EntityId> _shown = new();
    private readonly List<EntityId> _gone = new();
    private readonly HashSet<EntityId> _destroyed = new();
    private ulong _viewArrivedMsec;
    private int _epoch = int.MinValue;
    private long _viewTick = long.MinValue;
    private ViewFog? _fog;
    private ValueList<DepositView>? _shownDeposits;
    private readonly Dictionary<SideId, ViewFog> _spectatedFogs = new();
    private float _viewSpanSeconds = TickRate.TickSeconds;

    /// <summary>Where a Unit stood in the snapshot before the newest, and where it stands in the newest.</summary>
    private readonly record struct GuestPose(Vector3 From, float FromYaw, Vector3 To, float ToYaw);

    public GuestViewSync(MatchController match, MatchViewNodes nodes)
    {
        _match = match;
        _nodes = nodes;
        _buildings = new BuildingViewSync(match, nodes, static (building, _) => building.BecomeRemoteView());
        _units = new UnitViewSync(match, nodes);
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
        _nodes.StartSides(_match.Sides);

        foreach (SideId side in _match.Sides)
        {
            if (_nodes.SceneHqs.GetValueOrDefault(side) is not Building hq)
            {
                continue;
            }

            hq.BecomeRemoteView();
            hq.SetId(EntityId.None);
            hq.ConfigureBuilding(side, _match.Config.FactionOf(side).Hq, hq.FootprintSize, _match.Config);
            if (_match.HoldsSeat && _match.AreAllies(side, _match.LocalSide))
            {
                _nodes.Sides[side].RegisterBuilding(hq);
            }
            else
            {
                BuildingViewSync.HideSceneHq(hq);
            }
        }

        _shownDeposits = null;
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
        _buildings.Show(view, _destroyed);
        ShowUnits(view, sameTick, jump || !inTree);
        _nodes.ShowReservations(view);
        ShowDeposits(view, jump);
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
    /// A Spectator's view shows every Team's Units and buildings: each Team's fog is worked out from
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

    /// <summary>Draws the Guest's Units by the time since the newest snapshot came.</summary>
    public void Interpolate() => Interpolate((Time.GetTicksMsec() - _viewArrivedMsec) / 1000f);

    /// <summary>
    /// Draws the Guest's Units between the last two snapshots: from where the one before put them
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
            if (_nodes.Entities.TryGetUnit(entry.Key, out Unit? unit))
            {
                GuestPose pose = entry.Value;
                MatchViewNodes.Place(unit, pose.From.Lerp(pose.To, t), Mathf.LerpAngle(pose.FromYaw, pose.ToYaw, t));
            }
        }
    }

    private void ShowUnits(MatchView view, bool sameTick, bool jump)
    {
        _shown.Clear();
        foreach (UnitView shown in view.Units)
        {
            EntityId id = shown.Id;
            _shown.Add(id);
            Vector3 to = shown.Position.ToGodot();
            DropIfRetrained(shown);
            if (!_nodes.Entities.TryGetUnit(id, out Unit? unit))
            {
                ShowUnit(shown);
                _poses[id] = new GuestPose(to, shown.Yaw, to, shown.Yaw);
                continue;
            }

            unit.ShowView(shown);
            // The views resync (a restore): no slide from where it was.
            if (jump || !_poses.TryGetValue(id, out GuestPose last))
            {
                MatchViewNodes.Place(unit, to, shown.Yaw);
                _poses[id] = new GuestPose(to, shown.Yaw, to, shown.Yaw);
                continue;
            }

            _poses[id] = sameTick
                ? last with { To = to, ToYaw = shown.Yaw }
                : new GuestPose(last.To, last.ToYaw, to, shown.Yaw);
        }

        CollectNotShown(_nodes.Entities.UnitIds);
        foreach (EntityId id in _gone)
        {
            _poses.Remove(id);
            if (_nodes.Entities.RemoveUnit(id, out Unit? unit) && GodotObject.IsInstanceValid(unit))
            {
                _nodes.Unregister(unit);

                // A Unit destroyed in sight dies on screen; one that only left sight just goes.
                if (_destroyed.Contains(id))
                {
                    unit.ShowDestroyed();
                }
                else
                {
                    unit.QueueFree();
                }
            }
        }
    }

    /// <summary>Takes away the node of a Unit that has changed job since it was drawn; it is made anew as what it is now.</summary>
    private void DropIfRetrained(UnitView shown)
    {
        if (_nodes.Entities.TryGetUnit(shown.Id, out Unit? drawn) && drawn.Type != shown.Definition)
        {
            _nodes.Entities.Remove(drawn);
            _nodes.Unregister(drawn);
            drawn.QueueFree();
        }
    }

    /// <summary>Makes a view of the Host's Unit <paramref name="shown"/> on this Guest.</summary>
    public Unit ShowUnit(UnitView shown) =>
        _units.Make(shown.Id, shown.Side, shown.Definition, shown.Position.ToGodot(), shown.Yaw, unit =>
        {
            unit.ShowView(shown);
            MatchViewNodes.Place(unit, shown.Position.ToGodot(), shown.Yaw);
        });

    /// <summary>Draws the Host's building <paramref name="shown"/> on this Guest, making its view the first time.</summary>
    public Building ShowBuilding(BuildingView shown) => _buildings.Show(shown);

    /// <summary>Takes away the view of the Host's building <paramref name="id"/>; a starting HQ's scene view only hides.</summary>
    public void HideBuilding(EntityId id) => _buildings.Hide(id, _destroyed.Contains(id));

    /// <summary>Draws the Deposits of <paramref name="view"/>, which holds the list of the last one while nothing about them changed.</summary>
    private void ShowDeposits(MatchView view, bool isRestored)
    {
        if (ReferenceEquals(view.Deposits, _shownDeposits))
        {
            return;
        }

        _shownDeposits = view.Deposits;
        if (isRestored)
        {
            DropOtherDeposits(view);
        }

        foreach (DepositView shown in view.Deposits)
        {
            ShowDeposit(shown);
        }
    }

    /// <summary>After a restore: takes away the Deposits its Team hasn't found any more, and those whose id is another's now.</summary>
    private void DropOtherDeposits(MatchView view)
    {
        List<Deposit> deposits = _nodes.Deposits;
        for (int i = deposits.Count - 1; i >= 0; i--)
        {
            Deposit deposit = deposits[i];
            if (view.TryGetDeposit(deposit.Id, out DepositView same) && same.Good == deposit.Good && same.Position.ToGodot() == deposit.Position)
            {
                continue;
            }

            deposits.RemoveAt(i);
            _nodes.Entities.Remove(deposit);
            deposit.GetParent()?.RemoveChild(deposit);
            deposit.QueueFree();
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

        GoodDefinition definition = _match.Config.GetGoodDefinition(shown.Good) ?? Deposit.GetGoodDefinition(shown.Good);
        var deposit = Deposit.Instantiate(shown.Good, definition, definition.DepositYield, _match.Config.EnvironmentDepositScene(shown.Good));
        deposit.Name = $"Deposit_{shown.Good.Value.ToPascalCase()}_{id.Value}";
        deposit.Position = shown.Position.ToGodot();
        deposit.SetId(id);
        (float yaw, float scale) = DepositSpawner.AppearanceOf(_match.Map, id);
        deposit.SetAppearance(yaw, scale);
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
