using System;
using System.Collections.Generic;
using Godot;
using NexusClash.Entities.Buildings;
using NexusClash.Entities.Robots;
using NexusClash.Simulation;
using NexusClash.Simulation.Buildings;
using NexusClash.Simulation.Matches;
using NexusClash.Simulation.Orders;
using NexusClash.Simulation.Runner;
using NexusClash.Systems.Lan;
using NexusClash.Simulation.Replays;

namespace NexusClash.Match;

/// <summary>
/// The fixed simulation tick (ADR 0009): the <see cref="MatchRunner"/> runs a whole tick of the
/// match with its order sources (the seated Bots, or a Replay's recorded orders), then the views
/// redraw from it and its events play. Frames only decide how many ticks run and how far drawing is
/// between the last two.
/// </summary>
public sealed partial class MatchController
{
    private readonly SimulationClock _clock = new();
    private MatchRunner? _runner;

    /// <summary>True while the views play the tick that just ran: what they show the match already did.</summary>
    private bool _showingTick;

    /// <summary>What the last tick the match ran closed, or null before the first.</summary>
    public TickResult? LastTick { get; private set; }

    /// <summary>The match's Replay so far: what a Host records. Null on a LAN Guest and while a Replay plays.</summary>
    public NexusClash.Simulation.Replays.ReplayRecorder? Recorder => _runner?.Recorder;

    /// <summary>Raised after every simulation tick, once <see cref="CurrentTick"/> counts it.</summary>
    public event Action<MatchController>? TickCompleted;

    /// <summary>How many simulation ticks the match has run.</summary>
    public long CurrentTick => _simulation?.Tick ?? _lastView?.Tick ?? 0;

    /// <summary>Simulated match time: <see cref="CurrentTick"/> whole ticks.</summary>
    public float ElapsedSeconds => TickRate.SecondsOf(CurrentTick);

    /// <summary>Simulated seconds per real second; 0 stops the clock, 2 runs two ticks per tick of time.</summary>
    public float SimulationSpeed
    {
        get => _clock.Speed;
        set => _clock.Speed = value;
    }

    public override void _Process(double delta)
    {
        if (!_initialized)
        {
            return;
        }

        ApplyPendingPlayback();
        RunTicks(_clock.Advance(delta));
        InterpolateDrawing(_clock.InterpolationFraction);
    }

    /// <summary>Runs <paramref name="count"/> simulation ticks now, back to back.</summary>
    public void RunTicks(int count)
    {
        if (!_initialized)
        {
            InitializeMatch();
        }

        if (count <= 0 || _simulationHalted)
        {
            return;
        }

        _fogOfWar?.BeginTickBatch();
        try
        {
            for (int i = 0; i < count && !_simulationHalted; i++)
            {
                RunTick();
            }
        }
        finally
        {
            _fogOfWar?.EndTickBatch();
        }
    }

    /// <summary>The runner of this match, with the seated Bots (Seat order) or the Replay's recorded orders as its sources.</summary>
    private void CreateRunner()
    {
        List<IOrderSource> sources = new();
        if (_recordedOrders != null)
        {
            sources.Add(_recordedOrders);
        }
        else
        {
            foreach (SideId side in Sides)
            {
                if (_seatedBots.TryGetValue(side, out Simulation.Bot.MatchBot? bot))
                {
                    sources.Add(bot);
                }
            }
        }

        _runner = new MatchRunner(_simulation!, sources, record: _recordedOrders == null);
    }

    private void RunTick()
    {
        LanSession? lan = ActiveLanSession;
        // A LAN Guest runs no simulation, and the LAN Host's match starts once every Guest has loaded:
        // no tick counts before then, so a Replay of it starts at the same tick. After the end it
        // ticks on as Solo does, so late orders still get the match's answer. A Guest whose session
        // has closed still has no runner.
        if (_runner == null || (lan != null && (lan.IsLanGuest || (lan.IsLanHost && !lan.IsGameplayReady && !HasMatchEnded))))
        {
            return;
        }

        BeginRobotViewTick();
        TickResult result;
        _inTick = true;
        try
        {
            result = _runner.Step();
        }
        finally
        {
            _inTick = false;
        }

        LastTick = result;
        AnswerOrders(result);

        // Hits and deaths play first, as the tick dealt them; then every view redraws where the tick left it.
        _showingTick = true;
        try
        {
            foreach (TickEvent tickEvent in result.Events)
            {
                if (tickEvent is RobotProduced produced && _simulation!.TryGetRobot(produced.Robot, out _))
                {
                    OnRobotProduced(produced.Factory, produced.Robot);
                }
            }

            PlayTickEvents(result.Events);
            TakeView();
            SyncBuildingViews(result.Events);
            SyncRobotViews();
        }
        finally
        {
            _showingTick = false;
        }

        NotifyRobotCapChanges();
        ReconcileDepositViews();
        PublishView();
        TickCompleted?.Invoke(this);
    }

    /// <summary>Redraws every view after <see cref="MatchStaging"/> changed the match between ticks.</summary>
    internal void RedrawStaged()
    {
        if (_inTick || _simulation == null)
        {
            return;
        }

        _simulation.Fog.Refresh();
        TakeView();
        SyncBuildingViews([]);
        SyncRobotViews();
        PublishView();
    }

    /// <summary>
    /// Redraws every building view from the match: construction, Deconstruct and HP. A view whose
    /// building left the match dies when <paramref name="events"/> destroyed it, else leaves.
    /// </summary>
    private void SyncBuildingViews(IReadOnlyList<TickEvent> events)
    {
        HashSet<EntityId> destroyed = new();
        foreach (TickEvent tickEvent in events)
        {
            if (tickEvent is EntityDestroyed gone)
            {
                destroyed.Add(gone.Entity);
            }
        }

        List<Building> views = new();
        foreach (SideState side in _sides.Values)
        {
            views.AddRange(side.Buildings);
        }

        foreach (BuildingState state in _simulation!.Buildings)
        {
            // A Construction site an order placed this tick gets its view now.
            if (state.IsAlive && !_views.TryGetBuilding(state.Id, out _))
            {
                SpawnBuildingView(state);
            }
        }

        foreach (Building view in views)
        {
            if (!GodotObject.IsInstanceValid(view) || !view.IsBound || view.IsRemoteView || !view.IsInsideTree())
            {
                continue;
            }

            if (_simulation!.TryGetBuilding(view.Id, out BuildingState state))
            {
                // Only what the local viewer sees now redraws: a building out of sight, or one its
                // Team only remembers, keeps how it was last seen.
                if (!state.IsAlive || IsSeenNow(view.Id))
                {
                    view.SyncView(state);
                }
            }
            else
            {
                view.SyncGone(destroyed.Contains(view.Id) && !EffectsSuppressed);
            }
        }
    }

    private bool IsSeenNow(EntityId id) => _lastView == null || _lastView.Sees(id);

    private void InterpolateDrawing(float fraction)
    {
        foreach (SideState side in _sides.Values)
        {
            foreach (Robot robot in side.Robots)
            {
                if (GodotObject.IsInstanceValid(robot) && !robot.IsRemoteView)
                {
                    robot.Mover?.InterpolateDrawing(fraction);
                }
            }
        }
    }
}
