using System.Collections.Generic;
using Godot;
using NexusClash.Data;
using NexusClash.Entities.Buildings;
using NexusClash.Entities.Buildings.RobotFactory;
using NexusClash.Entities.Deposits;
using NexusClash.Entities.Robots;
using NexusClash.Entities.Robots.CombatRobot;
using NexusClash.Match;
using NexusClash.Systems.Goods;

namespace NexusClash.Systems.Bot;

/// <summary>Stateless query and geometry helpers shared by the Bot directors.</summary>
internal static class BotQueries
{
    public static BotTuningValues ResolveTuning(MatchConfig? config)
    {
        if (config?.BotTuning != null)
        {
            return config.BotTuning;
        }

        return MatchConfigSnapshot.GetDefault().BotTuning;
    }

    public static bool HasActiveOrBuildingStationServingDeposits(
        MatchController controller,
        SideState side,
        BuildingType stationType,
        RawResourceType resourceType)
    {
        float range = controller.Config!.ResourceStationDepositRange;
        IReadOnlyList<Building> buildings = side.Buildings;

        for (int i = 0; i < buildings.Count; i++)
        {
            Building b = buildings[i];
            if (b == null || !GodotObject.IsInstanceValid(b) || !b.IsAlive || b.Type != stationType)
            {
                continue;
            }

            if (controller.CountDepositsInRange(GetWorldPosition(b), resourceType, range) > 0)
            {
                return true;
            }
        }

        // If no matching Deposit remains anywhere on the map, don't block the rest of the tech tree.
        return FindNearestAvailableDeposit(controller, side, resourceType) == null;
    }

    public static Building? FindBestOperationalStationWithDeposits(
        MatchController controller,
        SideState side,
        BuildingType stationType,
        RawResourceType resourceType)
    {
        float range = controller.Config!.ResourceStationDepositRange;
        IReadOnlyList<Building> buildings = side.Buildings;
        for (int i = 0; i < buildings.Count; i++)
        {
            Building b = buildings[i];
            if (b == null || !GodotObject.IsInstanceValid(b) || !b.IsOperational || b.Type != stationType)
            {
                continue;
            }

            if (controller.CountDepositsInRange(GetWorldPosition(b), resourceType, range) > 0)
            {
                return b;
            }
        }

        return null;
    }

    public static Building? FindOperationalStationByResource(SideState side, RawResourceType resourceType)
    {
        BuildingType stationType = resourceType switch
        {
            RawResourceType.Wood => BuildingType.WoodStation,
            RawResourceType.Ore => BuildingType.OreStation,
            RawResourceType.Crystal => BuildingType.CrystalStation,
            _ => BuildingType.WoodStation
        };

        IReadOnlyList<Building> buildings = side.Buildings;
        for (int i = 0; i < buildings.Count; i++)
        {
            Building b = buildings[i];
            if (b != null && GodotObject.IsInstanceValid(b) && b.IsOperational && b.Type == stationType)
            {
                return b;
            }
        }

        return null;
    }

    /// <summary>
    /// The matching Deposit the side's Workers reach soonest from its HQ, by the ground path they
    /// walk (<see cref="BotGroundPaths"/>), not the straight line: on a Map with High ground the
    /// nearest Deposit as the crow flies can be up a Cliff with its Ramp far away. Deposits no path
    /// reaches are skipped.
    /// </summary>
    public static Deposit? FindNearestAvailableDeposit(MatchController controller, SideState side, RawResourceType resourceType)
    {
        List<Deposit> nearest = NearestAvailableDeposits(controller, side, resourceType, 1);
        return nearest.Count > 0 ? nearest[0] : null;
    }

    /// <summary>
    /// Up to <paramref name="max"/> matching Deposits in the order the side's Workers reach them
    /// from its HQ, as in <see cref="FindNearestAvailableDeposit"/>.
    /// </summary>
    public static List<Deposit> NearestAvailableDeposits(MatchController controller, SideState side, RawResourceType resourceType, int max)
    {
        List<(float Meters, Deposit Deposit)> found = new();
        IReadOnlyList<Deposit> deposits = controller.Deposits;
        if (deposits == null || side.HQ == null || !GodotObject.IsInstanceValid(side.HQ))
        {
            return new List<Deposit>();
        }

        for (int i = 0; i < deposits.Count; i++)
        {
            Deposit d = deposits[i];
            if (d == null || !GodotObject.IsInstanceValid(d) || d.IsDepleted || !d.Visible || d.ResourceType != resourceType)
            {
                continue;
            }

            float meters = BotGroundPaths.ApproachFromHq(controller, side.HQ, GetWorldPosition(d), d.FootprintSize);
            if (!float.IsInfinity(meters))
            {
                found.Add((meters, d));
            }
        }

        // Stable: equally near Deposits keep the order the match lists them in.
        List<Deposit> nearest = new(System.Math.Min(max, found.Count));
        foreach ((float _, Deposit deposit) in System.Linq.Enumerable.OrderBy(found, entry => entry.Meters))
        {
            if (nearest.Count >= max)
            {
                break;
            }

            nearest.Add(deposit);
        }

        return nearest;
    }

    public static int CountBuildings(SideState side, BuildingType type)
    {
        int count = 0;
        IReadOnlyList<Building> buildings = side.Buildings;
        for (int i = 0; i < buildings.Count; i++)
        {
            Building b = buildings[i];
            if (b != null && GodotObject.IsInstanceValid(b) && b.IsAlive && b.Type == type)
            {
                count++;
            }
        }
        return count;
    }

    public static int CountOperationalBuildings(SideState side, BuildingType type)
    {
        int count = 0;
        IReadOnlyList<Building> buildings = side.Buildings;
        for (int i = 0; i < buildings.Count; i++)
        {
            Building b = buildings[i];
            if (b != null && GodotObject.IsInstanceValid(b) && b.IsOperational && b.Type == type)
            {
                count++;
            }
        }
        return count;
    }

    public static int CountLiveRobots(SideState side, RobotType type)
    {
        int count = 0;
        IReadOnlyList<Robot> robots = side.Robots;
        for (int i = 0; i < robots.Count; i++)
        {
            Robot r = robots[i];
            if (r != null && GodotObject.IsInstanceValid(r) && r.IsAlive && r.Type == type)
            {
                count++;
            }
        }
        return count;
    }

    public static int CountQueuedOrBuildingRobots(SideState side, RobotType type)
    {
        int count = 0;
        IReadOnlyList<Building> buildings = side.Buildings;
        for (int i = 0; i < buildings.Count; i++)
        {
            Building b = buildings[i];
            if (b == null || !GodotObject.IsInstanceValid(b) || !b.IsAlive || b.Type != BuildingType.RobotFactory || b.RobotFactory == null)
            {
                continue;
            }

            RobotFactory rf = b.RobotFactory;
            if (rf.HasActiveBuild && rf.ActiveRobotType == type)
            {
                count++;
            }

            IReadOnlyList<RobotType> waiting = rf.WaitingQueue;
            for (int w = 0; w < waiting.Count; w++)
            {
                if (waiting[w] == type)
                {
                    count++;
                }
            }
        }
        return count;
    }

    public static bool IsFullyLoaded(Robot? robot)
    {
        return robot != null
            && GodotObject.IsInstanceValid(robot)
            && robot.IsAlive
            && robot.Combat != null
            && robot.MagazineCapacity > 0
            && robot.CurrentAmmo >= robot.MagazineCapacity;
    }

    public static bool IsRearming(CombatRobotLogic? combat)
    {
        return combat != null
            && (combat.State == CombatRobotState.Rearming || combat.State == CombatRobotState.WaitingForAmmo);
    }

    /// <summary>
    /// The HQ of the enemy Side <paramref name="side"/>'s attack groups march on: of the enemy Sides
    /// not yet Defeated, the HQ nearest by the ground path its Robots walk from its own HQ
    /// (<see cref="BotGroundPaths"/>), so a Side up a Cliff with its Ramp far away comes after one
    /// that is further in a straight line. HQs no ground path reaches are skipped. In 1v1 that is
    /// simply the other Side's HQ. Allies are never picked, and there is no coordination with them.
    /// The Bot knows each enemy's starting HQ; an HQ an enemy built counts once the Bot has seen it,
    /// or once that enemy has no known HQ left (its wave then sweeps on to find it).
    /// </summary>
    public static Building? FindNearestEnemyHq(MatchController controller, SideId side)
    {
        Building? ownHq = controller.GetSide(side)?.HQ;
        bool hasOwnHq = ownHq != null && GodotObject.IsInstanceValid(ownHq) && ownHq.IsAlive;
        Building? nearest = null;
        float bestMeters = float.PositiveInfinity;
        foreach (SideId enemy in controller.EnemiesOf(side))
        {
            // An HQ destroyed earlier in this tick is only resolved as Defeated at its end.
            if (controller.IsDefeated(enemy))
            {
                continue;
            }

            IReadOnlyList<Building> enemyHqs = controller.GetFinishedHqs(enemy);
            bool anyKnown = false;
            foreach (Building hq in enemyHqs)
            {
                anyKnown |= IsKnownEnemyHq(controller, side, hq);
            }

            foreach (Building hq in enemyHqs)
            {
                if (anyKnown && !IsKnownEnemyHq(controller, side, hq))
                {
                    continue;
                }

                Vector3 hqPos = GetWorldPosition(hq);
                float meters = hasOwnHq
                    ? BotGroundPaths.ApproachFromHq(controller, ownHq!, hqPos, hq.FootprintSize)
                    : HorizontalDistance(hqPos, Vector3.Zero);
                if (meters < bestMeters)
                {
                    bestMeters = meters;
                    nearest = hq;
                }
            }
        }

        return nearest;
    }

    private static bool IsKnownEnemyHq(MatchController controller, SideId side, Building hq) =>
        hq == controller.GetHq(hq.Side)
        || (controller.FogOfWar != null && controller.FogOfWar.IsInitialized && controller.FogOfWar.HasSideDiscoveredBuilding(side, hq));

    public static Vector3 GetHqRallyPoint(MatchController controller, Building ownHq)
    {
        float rallyDistance = ResolveTuning(controller.Config).RallyDistanceFromHq;
        Vector3 hqPos = GetWorldPosition(ownHq);
        Vector3 toCenter = Vector3.Zero - hqPos;
        toCenter.Y = 0f;
        Vector3 dir = toCenter.LengthSquared() > 0.01f ? toCenter.Normalized() : new Vector3(0f, 0f, -1f);
        Vector3 desired = hqPos + dir * rallyDistance;

        if (controller.NavigationRegion != null && controller.NavigationRegion.IsInsideTree())
        {
            Rid mapRid = controller.NavigationRegion.GetNavigationMap();
            if (MoveToTarget.TrySampleNavMesh(mapRid, desired, 6f, out Vector3 sampled))
            {
                return sampled;
            }
        }

        return desired;
    }

    public static void PruneDeadRobots(List<Robot> list)
    {
        for (int i = list.Count - 1; i >= 0; i--)
        {
            Robot r = list[i];
            if (r == null || !GodotObject.IsInstanceValid(r) || !r.IsAlive)
            {
                list.RemoveAt(i);
            }
        }
    }

    public static float GetAlternatingRingAngle(float baseAngle, int stepIndex, int totalSteps)
    {
        int offset = stepIndex == 0 ? 0 : ((stepIndex % 2 == 1) ? (stepIndex + 1) / 2 : -(stepIndex / 2));
        return baseAngle + offset * (Mathf.Pi * 2f / totalSteps);
    }

    public static Vector3 GetWorldPosition(Node3D node)
    {
        return node.IsInsideTree() ? node.GlobalPosition : node.Position;
    }

    public static float HorizontalSqrDistance(Vector3 a, Vector3 b)
    {
        float dx = a.X - b.X;
        float dz = a.Z - b.Z;
        return dx * dx + dz * dz;
    }

    public static float HorizontalDistance(Vector3 a, Vector3 b) => Mathf.Sqrt(HorizontalSqrDistance(a, b));
}
