using NexusClash.Simulation;
using System;
using System.Collections.Generic;
using Godot;
using NexusClash.Entities.Robots;
using NexusClash.Systems.Bot;
using NexusClash.Systems.Lan;

namespace NexusClash.Match;

/// <summary>
/// The fixed simulation tick (ADR 0009): the match's Side phase (each Side in Seat order, its
/// Robots by entity id then its buildings), HQ defeats, the Bot, the match's movement phase and
/// Fog of war, a whole tick at a time, then ticks the simulation's match and reconciles the Deposit views against it. Frames only decide how many ticks run and how
/// far drawing is between the last two.
/// </summary>
public sealed partial class MatchController
{
    private readonly SimulationClock _clock = new();

    /// <summary>Raised after every simulation tick, once <see cref="CurrentTick"/> counts it.</summary>
    public event Action<MatchController>? TickCompleted;

    /// <summary>How many simulation ticks the match has run.</summary>
    public long CurrentTick => _simulation?.Tick ?? 0;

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

    private void RunTick()
    {
        float dt = TickRate.TickSeconds;
        LanSession? lan = ActiveLanSession;
        // The LAN Host's match starts once every Guest has loaded: no tick counts before then, so
        // a Replay of it starts at the same tick.
        if (lan != null && lan.IsLanHost && !lan.IsGameplayReady)
        {
            _fogOfWar?.TickFog(dt);
            return;
        }

        FeedOrders(MatchOrderPhase.BetweenTicks);
        _inTick = true;
        try
        {
            if (lan == null || !lan.IsLanGuest)
            {
                BeginRobotViewTick();
                _runningTick = true;
                try
                {
                    // Sides in Seat order: each Robot by entity id (healing, queue, Worker or combat),
                    // then each building; then destroyed buildings leave the match and the navmesh.
                    _simulation!.RunSidePhase(HasMatchEnded, AfterBuildingTick);
                    PlayTickEvents();
                }
                finally
                {
                    _runningTick = false;
                }

                ResolveHqDefeatsOfTick();
                TickBots(dt);

                // Every Robot moves at once, steering around each other; dead Robots then leave the match.
                AdoptStagedRobotPoses();
                _runningTick = true;
                try
                {
                    _simulation.RunMovementPhase();
                    PlayTickEvents();
                }
                finally
                {
                    _runningTick = false;
                }

                SyncRobotViews();
            }

            _fogOfWar?.TickFog(dt);
        }
        finally
        {
            _inTick = false;
        }

        _simulation!.AdvanceTick();
        ReconcileDepositViews();
        TickCompleted?.Invoke(this);
    }

    /// <summary>
    /// A building's slot of the Side phase is done: the hits so far play, then its view redraws and
    /// runs its node parts (factories). The match fired a Turret in its slot already.
    /// </summary>
    private void AfterBuildingTick(Simulation.Buildings.BuildingState state)
    {
        PlayTickEvents();
        if (!_netIds.TryGetBuilding(state.Id.Value, out Entities.Buildings.Building? view) || view == null
            || !GodotObject.IsInstanceValid(view) || !view.IsInsideTree())
        {
            return;
        }

        view.SyncView(state);
        if (state.IsAlive)
        {
            view.TickParts(TickRate.TickSeconds, this);
        }
    }

    /// <summary>The Bot step: recorded Bot orders when playing a Replay, then each seated Bot in Side order and the scene's Bot if no Seat holds it.</summary>
    private void TickBots(float dt)
    {
        _inBotStep = true;
        try
        {
            FeedOrders(MatchOrderPhase.Bots);
            AdvanceBots(dt);
        }
        finally
        {
            _inBotStep = false;
        }
    }

    private void AdvanceBots(float dt)
    {
        bool sceneBotSeated = false;
        foreach (SideId side in Sides)
        {
            if (!_seatedBots.TryGetValue(side, out BotController? bot) || !GodotObject.IsInstanceValid(bot))
            {
                continue;
            }

            if (IsDefeated(side))
            {
                sceneBotSeated |= bot == _botController;
                continue;
            }

            sceneBotSeated |= bot == _botController;
            bot.AdvanceTick(dt, this);
        }

        if (!sceneBotSeated && _botController != null && GodotObject.IsInstanceValid(_botController))
        {
            _botController.AdvanceTick(dt, this);
        }
    }

    private void InterpolateDrawing(float fraction)
    {
        foreach (SideState side in _sides.Values)
        {
            foreach (Robot robot in side.Robots)
            {
                if (GodotObject.IsInstanceValid(robot) && !robot.IsNetworkProxy)
                {
                    robot.Mover?.InterpolateDrawing(fraction);
                }
            }
        }
    }
}
