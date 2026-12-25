using System;
using System.Collections.Generic;
using Godot;
using NexusClash.Entities.Buildings;
using NexusClash.Entities.Units;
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
        _hostViews?.Interpolate(_clock.InterpolationFraction);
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

        _hostViews?.BeginTick();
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
        List<TickEvent> seen = PlayTickEvents(result.Events);
        TakeView();
        _hostViews!.DrawTick(seen, _lastView, EffectsSuppressed);
        _hostViews.NotifyProducedUnits(result.Events);
        NotifyUnitCapChanges();
        _hostViews.DrawDeposits(_lastView);
        PublishView();
        TickCompleted?.Invoke(this);
    }
}
