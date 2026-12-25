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
using NexusClash.Simulation.Views;
using NexusClash.Systems.Lan;
using NexusClash.Simulation.Replays;

namespace NexusClash.Match;

/// <summary>
/// The fixed simulation tick (ADR 0009): the <see cref="MatchRunner"/> runs a whole tick of the
/// match with its order sources (the seated Bots, or a Replay's recorded orders), then its events
/// play. Once the frame's last tick has run the views redraw from it. Frames only decide how many
/// ticks run and how far drawing is between the last two.
/// </summary>
public sealed partial class MatchController
{
    private readonly SimulationClock _clock = new();
    private MatchRunner? _runner;
    /// <summary>True while ticks have run that the views haven't been redrawn for.</summary>
    private bool _hasUndrawnTicks;

    /// <summary>What the last tick the match ran closed, or null before the first.</summary>
    public TickResult? LastTick { get; private set; }

    /// <summary>The match's Replay so far: what a Host records. Null on a LAN Guest and while a Replay plays.</summary>
    public NexusClash.Simulation.Replays.ReplayRecorder? Recorder => _runner?.Recorder;

    /// <summary>
    /// Raised after every simulation tick, once <see cref="CurrentTick"/> counts it. The views and
    /// <see cref="LastView"/> may still be at an earlier tick of the same frame: they follow with its last.
    /// </summary>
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

    /// <summary>Runs <paramref name="count"/> simulation ticks now, back to back, playing the events of each, and draws where the last one left the match.</summary>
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

        for (int i = 0; i < count && !_simulationHalted; i++)
        {
            RunTick(isLast: i == count - 1);
        }

        if (_hasUndrawnTicks)
        {
            // The simulation halted before the last tick.
            DrawTicks();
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

    private void RunTick(bool isLast)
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

        _hostViews!.BeginTick(_hasUndrawnTicks);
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

        // Hits and deaths play first, as the tick dealt them; the views redraw later, where the frame's last tick left them.
        List<TickEvent> seen = PlayTickEvents(result.Events);
        if (!EffectsSuppressed)
        {
            _hostViews.NoteDeaths(seen);
        }

        _hasUndrawnTicks = true;
        MatchView? sight = null;
        if (!LocalViewer.IsSpectator)
        {
            // What the next tick's events are filtered by, so a player's view is taken every tick. A Spectator sees them all.
            TakeView();
            sight = _lastView;
        }

        // What just appeared gets its node at once, or the hits and shots of the frame's next ticks would find nobody to play on.
        if (isLast || _hostViews.LacksNodes(sight))
        {
            DrawTicks();
        }

        _hostViews.NotifyProducedUnits(result.Events);
        TickCompleted?.Invoke(this);
    }

    /// <summary>Redraws every view where the last tick left the match, with the deaths seen since they were last drawn.</summary>
    private void DrawTicks()
    {
        if (LocalViewer.IsSpectator)
        {
            TakeView();
        }

        _hasUndrawnTicks = false;
        _hostViews!.DrawEntities(_lastView);
        NotifyUnitCapChanges();
        _hostViews.DrawDeposits(_lastView);
        PublishView();
    }
}
