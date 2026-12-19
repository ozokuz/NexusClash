using System;
using System.Collections.Generic;
using Godot;
using NexusClash.Data;
using NexusClash.Entities.Buildings;
using NexusClash.Entities.Deposits;
using NexusClash.Entities.Robots;
using NexusClash.Simulation;
using NexusClash.Simulation.MapGeneration;
using NexusClash.Simulation.Bot;
using NexusClash.Systems.Lan;
using NexusClash.World;

namespace NexusClash.Match;

/// <summary>Spawns opening Workers and Deposits, stops Robots on match end, and wires LAN sync setup.</summary>
internal static class MatchSetup
{
    public static Robot SpawnRobot(
        MatchController match,
        EntityViews views,
        Dictionary<SideId, SideState> sides,
        MatchConfig? config,
        Node3D? robotsContainer,
        Systems.FogOfWar.FogOfWarSystem? fogOfWar,
        SideId side,
        RobotType type,
        Vector3 worldPosition,
        float yawRadians,
        bool registerImmediately)
    {
        Node parent = robotsContainer ?? (Node)match;
        Vector3 spawnPos = match.OnGround(worldPosition);
        if (match.TrySampleNavigation(spawnPos, 6f, out Vector3 sampled))
        {
            spawnPos = match.OnGround(sampled);
        }

        Robot robot = ArenaBuilder.CreateRobotNode(side, type, spawnPos, yawRadians, config, parent);
        match.KeepOnGround(robot);
        robot.Name = $"{side}_{type}_{sides[side].Robots.Count + 1}";

        match.BindRobot(robot);
        if (!robot.Id.IsNone)
        {
            views.Add(robot);
        }

        if (registerImmediately)
        {
            sides[side].RegisterRobot(robot);
        }

        if (fogOfWar != null && fogOfWar.IsInitialized)
        {
            SideId local = match.LocalSide;
            bool visible = side == local || fogOfWar.IsFullMapRevealEnabled
                || fogOfWar.IsEntityVisibleTo(local, robot);
            robot.SetVisibleToPlayer(visible);
        }

        return robot;
    }

    public static void SpawnDeposits(
        MatchController match,
        NexusClash.Simulation.Matches.Match simulation,
        GeneratedMap? map,
        MatchConfig? config,
        EntityViews views,
        List<Deposit> deposits,
        ref Node3D? depositsContainer,
        Action<Deposit> onDepleted)
    {
        deposits.Clear();
        if (map == null || config == null || map.Clusters.Count == 0)
        {
            return;
        }

        Node3D container = depositsContainer ?? new Node3D { Name = "Deposits" };
        if (depositsContainer == null)
        {
            match.AddChild(container);
            depositsContainer = container;
        }

        List<Deposit> spawned = DepositSpawner.SpawnViews(simulation, map, config, container);
        for (int i = 0; i < spawned.Count; i++)
        {
            Deposit d = spawned[i];
            views.Add(d);
            d.Depleted -= onDepleted;
            d.Depleted += onDepleted;
        }

        deposits.AddRange(spawned);
        if (spawned.Count > 0)
        {
            match.SyncNavigation();
        }
    }

    /// <summary>Has a Bot play every Seat a Bot holds, unless Bots are off for the match. Fills <paramref name="seatedBots"/> by Side.</summary>
    public static void SeatBots(MatchSeats seats, bool enabled, Dictionary<SideId, MatchBot> seatedBots)
    {
        seatedBots.Clear();
        if (!enabled)
        {
            return;
        }

        for (int i = 0; i < seats.Count; i++)
        {
            var side = (SideId)i;
            if (seats[side] == SeatOccupant.Bot)
            {
                seatedBots[side] = new MatchBot(side);
            }
        }
    }

    public static LanMatchSync EnsureLanSync(MatchController match, LanMatchSync? existing)
    {
        LanMatchSync? sync = existing;
        if (sync == null || !GodotObject.IsInstanceValid(sync))
        {
            int childCount = match.GetChildCount();
            for (int i = 0; i < childCount; i++)
            {
                if (match.GetChild(i) is LanMatchSync child && GodotObject.IsInstanceValid(child) && !child.IsQueuedForDeletion())
                {
                    sync = child;
                    break;
                }
            }

            if (sync == null)
            {
                sync = new LanMatchSync { Name = "LanMatchSync" };
                match.AddChild(sync);
            }
        }

        sync.Initialize(match, LanSession.From(match));
        return sync;
    }
}
