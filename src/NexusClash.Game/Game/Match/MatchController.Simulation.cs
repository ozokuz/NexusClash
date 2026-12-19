using NexusClash.Simulation;
using System;
using System.Collections.Generic;
using Godot;
using NexusClash.Entities.Buildings;
using NexusClash.Entities.Robots;
using NexusClash.Systems.Bot;
using NexusClash.Systems.Lan;

namespace NexusClash.Match;

/// <summary>
/// The fixed simulation tick (ADR 0009): one loop advances every Robot, building, the Bot and Fog
/// of war, in a fixed order (Sides in Seat order), a whole tick at a time, then ticks the
/// simulation's match and reconciles the Deposit views against it. Frames only decide how many ticks run and how
/// far drawing is between the last two.
/// </summary>
public sealed partial class MatchController
{
    private readonly SimulationClock _clock = new();
    private readonly List<Robot> _tickRobots = new();
    private readonly List<Building> _tickBuildings = new();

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
                _runningTick = true;
                try
                {
                    AdvanceSides(dt);
                }
                finally
                {
                    _runningTick = false;
                }

                ResolveHqDefeatsOfTick();
                TickBots(dt);
                TickMovement(dt);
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

    private void AdvanceSides(float dt)
    {
        foreach (SideId sideId in Sides)
        {
            if (!_sides.TryGetValue(sideId, out SideState? side))
            {
                continue;
            }

            _tickRobots.Clear();
            _tickRobots.AddRange(side.Robots);
            foreach (Robot robot in _tickRobots)
            {
                if (GodotObject.IsInstanceValid(robot) && robot.IsInsideTree())
                {
                    robot.TickSimulation(dt, this);
                }
            }

            _tickBuildings.Clear();
            _tickBuildings.AddRange(side.Buildings);
            foreach (Building building in _tickBuildings)
            {
                if (GodotObject.IsInstanceValid(building) && building.IsInsideTree())
                {
                    building.TickSimulation(dt, this);
                }
            }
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
