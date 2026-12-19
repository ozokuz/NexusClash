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
/// of war, in a fixed order (Sides in Seat order), a whole tick at a time. Frames only decide how many ticks run and how
/// far drawing is between the last two.
/// </summary>
public sealed partial class MatchController
{
    private readonly SimulationClock clock = new();
    private readonly List<Robot> tickRobots = new();
    private readonly List<Building> tickBuildings = new();
    private long currentTick;

    /// <summary>Raised after every simulation tick, once <see cref="CurrentTick"/> counts it.</summary>
    public event Action<MatchController>? TickCompleted;

    /// <summary>How many simulation ticks the match has run.</summary>
    public long CurrentTick => currentTick;

    /// <summary>Simulated match time: <see cref="CurrentTick"/> whole ticks.</summary>
    public float ElapsedSeconds => TickRate.SecondsOf(currentTick);

    /// <summary>Simulated seconds per real second; 0 stops the clock, 2 runs two ticks per tick of time.</summary>
    public float SimulationSpeed
    {
        get => clock.Speed;
        set => clock.Speed = value;
    }

    public override void _Process(double delta)
    {
        if (!initialized)
        {
            return;
        }

        ApplyPendingPlayback();
        RunTicks(clock.Advance(delta));
        InterpolateDrawing(clock.InterpolationFraction);
    }

    /// <summary>Runs <paramref name="count"/> simulation ticks now, back to back.</summary>
    public void RunTicks(int count)
    {
        if (!initialized)
        {
            InitializeMatch();
        }

        if (count <= 0 || simulationHalted)
        {
            return;
        }

        fogOfWar?.BeginTickBatch();
        try
        {
            for (int i = 0; i < count && !simulationHalted; i++)
            {
                RunTick();
            }
        }
        finally
        {
            fogOfWar?.EndTickBatch();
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
            fogOfWar?.TickFog(dt);
            return;
        }

        FeedOrders(MatchOrderPhase.BetweenTicks);
        inTick = true;
        try
        {
            if (lan == null || !lan.IsLanGuest)
            {
                runningTick = true;
                try
                {
                    AdvanceSides(dt);
                }
                finally
                {
                    runningTick = false;
                }

                ResolveHqDefeatsOfTick();
                TickBots(dt);
                TickMovement(dt);
            }

            fogOfWar?.TickFog(dt);
        }
        finally
        {
            inTick = false;
        }

        currentTick++;
        TickCompleted?.Invoke(this);
    }

    private void AdvanceSides(float dt)
    {
        foreach (SideId sideId in Sides)
        {
            if (!sides.TryGetValue(sideId, out SideState? side))
            {
                continue;
            }

            tickRobots.Clear();
            tickRobots.AddRange(side.Robots);
            foreach (Robot robot in tickRobots)
            {
                if (GodotObject.IsInstanceValid(robot) && robot.IsInsideTree())
                {
                    robot.TickSimulation(dt, this);
                }
            }

            tickBuildings.Clear();
            tickBuildings.AddRange(side.Buildings);
            foreach (Building building in tickBuildings)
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
        inBotStep = true;
        try
        {
            FeedOrders(MatchOrderPhase.Bots);
            AdvanceBots(dt);
        }
        finally
        {
            inBotStep = false;
        }
    }

    private void AdvanceBots(float dt)
    {
        bool sceneBotSeated = false;
        foreach (SideId side in Sides)
        {
            if (!seatedBots.TryGetValue(side, out BotController? bot) || !GodotObject.IsInstanceValid(bot))
            {
                continue;
            }

            if (IsDefeated(side))
            {
                sceneBotSeated |= bot == botController;
                continue;
            }

            sceneBotSeated |= bot == botController;
            bot.AdvanceTick(dt, this);
        }

        if (!sceneBotSeated && botController != null && GodotObject.IsInstanceValid(botController))
        {
            botController.AdvanceTick(dt, this);
        }
    }

    private void InterpolateDrawing(float fraction)
    {
        foreach (SideState side in sides.Values)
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
