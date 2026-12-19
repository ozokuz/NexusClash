using System;
using System.Collections.Generic;
using Godot;
using NexusClash.Data;
using NexusClash.Entities.Buildings;
using NexusClash.Entities.Deposits;
using NexusClash.Entities.Robots;
using NexusClash.Simulation;
using NexusClash.Simulation.MapGeneration;
using NexusClash.Systems.Bot;
using NexusClash.Systems.Lan;
using NexusClash.World;

namespace NexusClash.Match;

/// <summary>Spawns opening Workers and Deposits, stops Robots on match end, and wires LAN sync setup.</summary>
internal static class MatchSetup
{
    public static Robot SpawnRobot(
        MatchController match,
        MatchNetIdRegistry netIds,
        Dictionary<SideId, SideState> sides,
        MatchConfig? config,
        NavigationRegion3D? navigationRegion,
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
        if (navigationRegion != null && navigationRegion.IsInsideTree())
        {
            Rid mapRid = navigationRegion.GetNavigationMap();
            if (MoveToTarget.TrySampleNavMesh(mapRid, spawnPos, 6f, out Vector3 sampled))
            {
                spawnPos = match.OnGround(sampled);
            }
        }

        Robot robot = ArenaBuilder.CreateRobotNode(side, type, spawnPos, yawRadians, config, parent);
        match.KeepOnGround(robot);
        robot.Name = $"{side}_{type}_{sides[side].Robots.Count + 1}";

        netIds.AssignRobotNetIdIfNeeded(robot);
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

    public static void SpawnOpeningWorkers(MatchController match, MatchConfig? config, SideId side, Building? hq)
    {
        int count = config != null ? Mathf.Max(0, config.StartingWorkers) : 0;
        if (count == 0 || hq == null)
        {
            return;
        }

        Vector3 hqPos = hq.IsInsideTree() ? hq.GlobalPosition : hq.Position;
        Building? enemyHq = match.GetHq(match.EnemiesOf(side)[0]);
        Vector3 facing = enemyHq != null ? (enemyHq.IsInsideTree() ? enemyHq.GlobalPosition : enemyHq.Position) : Vector3.Zero;
        Vector3 toCenter = facing - hqPos;
        toCenter.Y = 0f;
        Vector3 forward = toCenter.LengthSquared() > 0.01f ? toCenter.Normalized() : Vector3.Forward;
        float baseAngle = Mathf.Atan2(forward.Z, forward.X);
        float yaw = Mathf.Atan2(forward.X, forward.Z);
        float spawnRadius = Mathf.Max(hq.FootprintSize.X, hq.FootprintSize.Y) * 0.5f + 2.5f;

        for (int i = 0; i < count; i++)
        {
            float t = count > 1 ? (i / (float)(count - 1)) - 0.5f : 0f;
            float angle = baseAngle + t * (Mathf.Pi * 0.75f);
            Vector3 desiredPos = hqPos + new Vector3(Mathf.Cos(angle) * spawnRadius, 0f, Mathf.Sin(angle) * spawnRadius);

            Robot robot = match.SpawnRobot(side, RobotType.Worker, desiredPos, yaw, registerImmediately: true);
            robot.Name = $"{side}_Worker_{i + 1}";
        }
    }

    public static void SpawnDeposits(
        MatchController match,
        NexusClash.Simulation.Matches.Match simulation,
        GeneratedMap? map,
        MatchConfig? config,
        MatchNetIdRegistry netIds,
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
            netIds.AssignDepositNetIdIfNeeded(d);
            d.Depleted -= onDepleted;
            d.Depleted += onDepleted;
        }

        deposits.AddRange(spawned);
        if (spawned.Count > 0)
        {
            match.RebakeNavigationSync();
        }
    }

    public static void StopAllRobots(Dictionary<SideId, SideState> sides)
    {
        foreach (SideState side in sides.Values)
        {
            IReadOnlyList<Robot> sideRobots = side.Robots;
            for (int i = 0; i < sideRobots.Count; i++)
            {
                Robot r = sideRobots[i];
                if (r != null && GodotObject.IsInstanceValid(r) && r.IsAlive)
                {
                    r.Mover?.Stop();
                }
            }
        }
    }

    /// <summary>
    /// Has a Bot play every Seat a Bot holds: <paramref name="orangeBot"/> (the match scene's Bot)
    /// plays Orange, and a Bot added beside it plays each other Bot Seat. Fills <paramref name="seatedBots"/> by Side.
    /// </summary>
    public static void SeatBots(
        MatchController match,
        MatchSeats seats,
        BotController? orangeBot,
        bool enabled,
        Dictionary<SideId, BotController> seatedBots)
    {
        seatedBots.Clear();
        if (orangeBot == null)
        {
            return;
        }

        bool orangeIsBot = enabled && seats[SideId.Orange] == SeatOccupant.Bot;
        orangeBot.SetBotEnabled(orangeIsBot);
        if (orangeIsBot)
        {
            orangeBot.ConfigureSide(SideId.Orange, match);
            seatedBots[SideId.Orange] = orangeBot;
        }

        if (!enabled)
        {
            return;
        }

        // One Bot per Bot Seat: the scene authors Orange's, so the others join it for this match only.
        for (int i = 0; i < seats.Count; i++)
        {
            var side = (SideId)i;
            if (side == SideId.Orange || seats[side] != SeatOccupant.Bot)
            {
                continue;
            }

            BotController bot = new() { Name = $"{side}BotController" };
            bot.ConfigureSide(side, match);
            (orangeBot.GetParent() ?? match).AddChild(bot);
            bot.SetBotEnabled(true);
            seatedBots[side] = bot;
        }
    }

    public static void DisableBotForLan(BotController? botController, ref bool botEnabledForMatch)
    {
        botEnabledForMatch = false;
        if (botController != null)
        {
            botController.SetBotEnabled(false);
            botController.SetProcess(false);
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
