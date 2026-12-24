using System;
using System.Collections.Generic;
using System.Numerics;
using NexusClash.Simulation.Buildings;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Goods;
using NexusClash.Simulation.Movement;
using NexusClash.Simulation.Production;
using NexusClash.Simulation.Robots;

namespace NexusClash.Simulation.Matches;

/// <summary>
/// Factory production: Robot Factory queues and automatic factory cycles, run in each factory's
/// building slot of the Side phase. A Robot build takes a Robot cap slot and its cost when it
/// starts; the finished Robot spawns on reachable navmesh next to the factory.
/// </summary>
public sealed partial class Match
{
    private readonly int[] _reservedRobotSlots = new int[SideIds.All.Count];


    /// <summary>What counts against <paramref name="side"/>'s Robot cap: its live Robots and its running Robot builds.</summary>
    public int RobotCountOf(SideId side)
    {
        int count = _reservedRobotSlots[(int)side];
        foreach (RobotState robot in _robots)
        {
            if (robot.Side == side && robot.IsAlive)
            {
                count++;
            }
        }

        return count;
    }

    /// <summary>
    /// Adds <paramref name="robot"/> to the back of Robot Factory <paramref name="factory"/>'s queue; false when it is
    /// no live Robot Factory. The EnqueueRobot order checks the rest (the Robot type, a full queue) first.
    /// </summary>
    private bool EnqueueRobot(EntityId factory, DefinitionId robot)
    {
        if (!TryGetLiveFactory(factory, out BuildingState building, out RobotFactoryState queue))
        {
            return false;
        }

        Definitions.GetRobot(robot);
        queue.Enqueue(robot);
        TryStartRobotBuild(building, queue);
        return true;
    }

    /// <summary>Takes the waiting entry at <paramref name="index"/> (0 = next to start) off the queue; nothing was charged for it.</summary>
    private bool RemoveWaiting(EntityId factory, int index)
    {
        if (!TryGetLiveFactory(factory, out BuildingState building, out RobotFactoryState queue) || !queue.RemoveWaiting(index))
        {
            return false;
        }

        TryStartRobotBuild(building, queue);
        return true;
    }

    /// <summary>Pauses or resumes a Robot Factory or an automatic factory; false when nothing changed.</summary>
    private bool SetFactoryPaused(EntityId factory, bool paused)
    {
        if (!_buildingsById.TryGetValue(factory, out BuildingState? building) || !building.IsAlive)
        {
            return false;
        }

        if (building.RobotFactory is RobotFactoryState queue && queue.IsPaused != paused)
        {
            queue.SetPaused(paused);
            TryStartRobotBuild(building, queue);
            return true;
        }

        if (building.AutomaticFactory is AutomaticFactoryState cycle && cycle.IsPaused != paused)
        {
            cycle.SetPaused(paused);
            TryStartCycle(building, cycle);
            return true;
        }

        return false;
    }

    /// <summary>
    /// Where a Robot made at <paramref name="building"/> stands: the first navmesh point on rings
    /// around its footprint (facing the Map's centre first) that is clear of Robots and can reach the
    /// Map's centre or its Side's HQ. With <paramref name="allowFallback"/>, a point in front of it when no ring point works.
    /// </summary>
    public bool TryFindSpawnPoint(EntityId building, bool allowFallback, out Vector3 position, out float yaw)
    {
        if (!_buildingsById.TryGetValue(building, out BuildingState? state))
        {
            position = default;
            yaw = 0f;
            return false;
        }

        return TryFindSpawnPoint(state, allowFallback, out position, out yaw);
    }

    private void TickProduction(BuildingState building)
    {
        const float seconds = TickRate.TickSeconds;
        if (building.RobotFactory is RobotFactoryState queue)
        {
            TickRobotFactory(building, queue, seconds);
        }
        else if (building.AutomaticFactory is AutomaticFactoryState cycle)
        {
            TickAutomaticFactory(building, cycle, seconds);
        }
    }

    private void TickRobotFactory(BuildingState building, RobotFactoryState queue, float seconds)
    {
        if (!building.IsOperational)
        {
            queue.SetBlock(ProductionBlock.UnderConstruction, default);
            return;
        }

        if (queue.IsPaused)
        {
            return;
        }

        if (queue.HasActiveBuild && queue.Advance(seconds))
        {
            CompleteRobotBuild(building, queue);
        }

        TryStartRobotBuild(building, queue);
    }

    private void TryStartRobotBuild(BuildingState building, RobotFactoryState queue)
    {
        if (!building.IsOperational || queue.HasActiveBuild || queue.IsPaused || queue.Waiting.Count == 0)
        {
            return;
        }

        RobotRecord next = Definitions.GetRobot(queue.Waiting[0]);
        if (RobotCountOf(building.Side) >= Definitions.Rules.MaxRobotsPerSide)
        {
            queue.SetBlock(ProductionBlock.RobotCap, default);
            return;
        }

        GoodAmounts cost = next.BuildCost;
        GoodsContext at = new(building.Id, building.Position);
        if (!Goods.TryCharge(building.Side, at, cost))
        {
            queue.SetBlock(ProductionBlock.MissingGoods, MissingGoods(building.Side, at, cost, queue.Missing));
            return;
        }

        _reservedRobotSlots[(int)building.Side]++;
        queue.StartNext(SimMath.Max(Definitions.Rules.MinimumProductionSeconds, next.BuildSeconds));
    }

    private void CompleteRobotBuild(BuildingState building, RobotFactoryState queue)
    {
        DefinitionId robot = queue.EndActiveBuild();
        ReleaseRobotSlot(building.Side);
        TryFindSpawnPoint(building, allowFallback: true, out Vector3 position, out float yaw);
        EntityId spawned = SpawnRobot(building.Side, robot, position, yaw);
        _tickEvents.Add(new RobotProduced(_tick, building.Side, position, building.Id, spawned));
    }

    private void TickAutomaticFactory(BuildingState building, AutomaticFactoryState cycle, float seconds)
    {
        if (!building.IsOperational || !Definitions.TryGetRecipe(building.Definition, out FactoryRecipeRecord? recipe))
        {
            return;
        }

        if (cycle.IsPaused)
        {
            return;
        }

        if (!cycle.IsProducing && !TryStartCycle(building, cycle))
        {
            return;
        }

        if (!cycle.Advance(seconds))
        {
            return;
        }

        Goods.Deposit(
            building.Side,
            new GoodsContext(building.Id, building.Position),
            recipe.OutputGood,
            recipe.OutputAmount);
        TryStartCycle(building, cycle);
    }

    private bool TryStartCycle(BuildingState building, AutomaticFactoryState cycle)
    {
        if (!building.IsOperational || cycle.IsPaused || cycle.IsProducing
            || !Definitions.TryGetRecipe(building.Definition, out FactoryRecipeRecord? recipe))
        {
            return false;
        }

        GoodAmounts inputs = recipe.Inputs;
        GoodsContext at = new(building.Id, building.Position);
        if (!Goods.TryCharge(building.Side, at, inputs))
        {
            cycle.SetBlock(ProductionBlock.MissingGoods, MissingGoods(building.Side, at, inputs, cycle.Missing));
            return false;
        }

        cycle.Start(SimMath.Max(Definitions.Rules.MinimumProductionSeconds, recipe.CycleSeconds));
        return true;
    }

    /// <summary>A factory left the match: its running Robot build gives its cap slot back and its queue empties. Nothing is refunded.</summary>
    private void EndProduction(BuildingState building)
    {
        if (building.RobotFactory is not RobotFactoryState queue)
        {
            return;
        }

        if (queue.HasActiveBuild)
        {
            queue.EndActiveBuild();
            ReleaseRobotSlot(building.Side);
        }

        queue.ClearWaiting();
    }

    private void ReleaseRobotSlot(SideId side)
    {
        if (_reservedRobotSlots[(int)side] > 0)
        {
            _reservedRobotSlots[(int)side]--;
        }
    }

    private bool TryGetLiveFactory(EntityId factory, out BuildingState building, out RobotFactoryState queue)
    {
        queue = null!;
        if (!_buildingsById.TryGetValue(factory, out building!) || !building.IsAlive || building.RobotFactory == null)
        {
            return false;
        }

        queue = building.RobotFactory;
        return true;
    }

    /// <summary>
    /// What <paramref name="side"/> lacks at <paramref name="at"/> to pay <paramref name="cost"/>. A blocked
    /// factory asks every tick, so an unchanged shortage is returned as <paramref name="known"/> without allocating.
    /// </summary>
    private GoodAmounts MissingGoods(SideId side, GoodsContext at, GoodAmounts cost, GoodAmounts known)
    {
        int goodsShort = 0;
        bool unchanged = true;
        foreach (GoodAmount amount in cost)
        {
            int missing = SimMath.Max(0, amount.Amount - Goods.Available(side, at, amount.Good));
            goodsShort += missing > 0 ? 1 : 0;
            unchanged &= known[amount.Good] == missing;
        }

        if (unchanged && known.Count == goodsShort)
        {
            return known;
        }

        List<GoodAmount> shortage = new(goodsShort);
        foreach (GoodAmount amount in cost)
        {
            shortage.Add(new GoodAmount(amount.Good, SimMath.Max(0, amount.Amount - Goods.Available(side, at, amount.Good))));
        }

        return [.. shortage];
    }

    private bool TryFindSpawnPoint(BuildingState building, bool allowFallback, out Vector3 position, out float yaw)
    {
        Vector3 center = building.Position;
        float halfX = building.Footprint.X * 0.5f;
        float halfZ = building.Footprint.Y * 0.5f;
        float baseRadius = SimMath.Max(halfX, halfZ);

        Vector3 forward = new(-center.X, 0f, -center.Z);
        forward = SimMath.LengthSquared(forward) > 0.01f ? SimMath.Normalize(forward) : Vector3.UnitZ;
        float baseAngle = (float)SimMath.Atan2(forward.Z, forward.X);
        float fallbackYaw = (float)SimMath.Atan2(forward.X, forward.Z);

        bool hasReference = TryGetReachabilityReference(building.Side, out Vector3 reference);
        if (!allowFallback && !hasReference)
        {
            position = default;
            yaw = 0f;
            return false;
        }

        // Pass 1 keeps clear of Robots; pass 2 allows crowding when the ring is full.
        for (int pass = 0; pass < 2; pass++)
        {
            for (int r = 0; r < Definitions.Rules.SpawnRingMargins.Count; r++)
            {
                float ringRadius = baseRadius + Definitions.Rules.SpawnRingMargins[r];
                for (int s = 0; s < Definitions.Rules.SpawnRingSteps; s++)
                {
                    int stepOffset = s == 0 ? 0 : (s % 2 == 1 ? (s + 1) / 2 : -(s / 2));
                    float angle = baseAngle + stepOffset * (float)(SimMath.Pi * 2.0 / Definitions.Rules.SpawnRingSteps);
                    Vector3 candidate = center + new Vector3((float)SimMath.Cos(angle) * ringRadius, 0f, (float)SimMath.Sin(angle) * ringRadius);
                    if (!TrySampleNavMesh(candidate, 1.8f, out Vector3 sampled)
                        || IsInsideRect(sampled, center, halfX + 0.35f, halfZ + 0.35f)
                        || (pass == 0 && IsCrowdedByRobots(sampled, 0.95f))
                        || (hasReference && !IsPathComplete(sampled, reference)))
                    {
                        continue;
                    }

                    position = sampled;
                    float faceX = sampled.X - center.X;
                    float faceZ = sampled.Z - center.Z;
                    yaw = faceX * faceX + faceZ * faceZ > 0.01f ? (float)SimMath.Atan2(faceX, faceZ) : fallbackYaw;
                    return true;
                }
            }
        }

        Vector3 fallback = center + forward * (baseRadius + 1.5f);
        yaw = fallbackYaw;
        if (allowFallback && TrySampleNavMesh(fallback, 8f, out Vector3 fallbackHit))
        {
            position = fallbackHit;
            return true;
        }

        position = new Vector3(fallback.X, GroundHeightAt(fallback), fallback.Z);
        return false;
    }

    /// <summary>A point a spawned Robot must reach: the Map's centre, else in front of its Side's HQ.</summary>
    private bool TryGetReachabilityReference(SideId side, out Vector3 reference)
    {
        if (TrySampleNavMesh(Vector3.Zero, 8f, out reference))
        {
            return true;
        }

        foreach (BuildingState hq in _buildings)
        {
            if (hq.Side != side || !hq.IsAlive || !IsHq(hq))
            {
                continue;
            }

            Vector3 toCenter = new(-hq.Position.X, 0f, -hq.Position.Z);
            Vector3 dir = SimMath.LengthSquared(toCenter) > 0.01f ? SimMath.Normalize(toCenter) : Vector3.UnitZ;
            Vector3 nearHq = hq.Position + dir * (SimMath.Max(hq.Footprint.X, hq.Footprint.Y) * 0.5f + 2f);
            return TrySampleNavMesh(nearHq, 6f, out reference);
        }

        reference = Vector3.Zero;
        return false;
    }

    private bool IsPathComplete(Vector3 from, Vector3 to)
    {
        Vector3[] path = FindPath(from, to);
        return path.Length > 0 && RobotMover.FlatDistance(path[^1], to) <= Definitions.Rules.PathEndpointTolerance;
    }

    private bool IsCrowdedByRobots(Vector3 point, float minDistance)
    {
        foreach (RobotState robot in _robots)
        {
            if (robot.IsAlive && RobotMover.FlatDistance(robot.Position, point) < minDistance)
            {
                return true;
            }
        }

        return false;
    }

    private static bool IsInsideRect(Vector3 point, Vector3 center, float halfX, float halfZ) =>
        SimMath.Abs(point.X - center.X) < halfX && SimMath.Abs(point.Z - center.Z) < halfZ;

    private void WalkProduction(IStateWalker walker)
    {
        for (int i = 0; i < _reservedRobotSlots.Length; i++)
        {
            walker.Walk(ref _reservedRobotSlots[i]);
        }
    }
}
