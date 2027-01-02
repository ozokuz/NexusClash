using System;
using System.Collections.Generic;
using System.Numerics;
using NexusClash.Simulation.Buildings;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Goods;
using NexusClash.Simulation.Movement;
using NexusClash.Simulation.Production;
using NexusClash.Simulation.Units;

namespace NexusClash.Simulation.Matches;

/// <summary>
/// Factory production: Production building queues and automatic factory cycles, run in each factory's
/// building slot of the Side phase. A Unit build takes its room in the Unit cap and its cost when it
/// starts; the finished Unit spawns on reachable navmesh next to the factory.
/// </summary>
public sealed partial class Match
{
    /// <summary>
    /// Adds <paramref name="unit"/> to the back of Production building <paramref name="factory"/>'s queue; false when it is
    /// no live Production building. The EnqueueUnit order checks the rest (the Unit type, a full queue) first.
    /// </summary>
    private bool EnqueueUnit(EntityId factory, DefinitionId unit)
    {
        if (!TryGetLiveFactory(factory, out BuildingState building, out ProductionBuildingState queue))
        {
            return false;
        }

        Definitions.GetUnit(unit);
        queue.Enqueue(unit);
        SizeTrays(building);
        TryStartUnitBuild(building, queue);
        return true;
    }

    /// <summary>Takes the waiting entry at <paramref name="index"/> (0 = next to start) off the queue; nothing was charged for it.</summary>
    private bool RemoveWaiting(EntityId factory, int index)
    {
        if (!TryGetLiveFactory(factory, out BuildingState building, out ProductionBuildingState queue) || !queue.RemoveWaiting(index))
        {
            return false;
        }

        SizeTrays(building);
        TryStartUnitBuild(building, queue);
        return true;
    }

    /// <summary>Pauses or resumes a Production building or an automatic factory; false when nothing changed.</summary>
    private bool SetFactoryPaused(EntityId factory, bool paused)
    {
        if (!_buildingsById.TryGetValue(factory, out BuildingState? building) || !building.IsAlive)
        {
            return false;
        }

        if (building.ProductionBuilding is ProductionBuildingState queue && queue.IsPaused != paused)
        {
            queue.SetPaused(paused);
            TryStartUnitBuild(building, queue);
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
    /// Where a Unit made at <paramref name="building"/> stands: the first navmesh point on rings
    /// around its footprint (facing the Map's centre first) that is clear of Units and can reach the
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
        building.Works.HasWorked = false;
        if (building.ProductionBuilding is ProductionBuildingState queue)
        {
            TickProductionBuilding(building, queue, seconds);
        }
        else if (building.AutomaticFactory is AutomaticFactoryState cycle)
        {
            TickAutomaticFactory(building, cycle, seconds);
        }
    }

    private void TickProductionBuilding(BuildingState building, ProductionBuildingState queue, float seconds)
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

        float speed = WorkSpeedOf(building);
        if (speed <= 0f)
        {
            // One that asks for no crew lacks none: whatever else has no name of its own is a rest.
            queue.SetBlock(StandstillOf(building) is not ProductionBlock.NoCrew and var why ? why : ProductionBlock.Resting, default);
            return;
        }

        if (queue.Block is ProductionBlock.Resting or ProductionBlock.Stopped or ProductionBlock.HeldUp or ProductionBlock.NoPower or ProductionBlock.CrewResting or ProductionBlock.CrewNextDoor or ProductionBlock.FaultyPattern)
        {
            queue.SetBlock(ProductionBlock.None, default);
        }

        building.Works.HasWorked = queue.HasActiveBuild;
        if (queue.HasActiveBuild && queue.Advance(seconds * speed))
        {
            CompleteUnitBuild(building, queue);
        }

        TryStartUnitBuild(building, queue);
    }

    private void TryStartUnitBuild(BuildingState building, ProductionBuildingState queue)
    {
        if (!building.IsOperational || queue.HasActiveBuild || queue.IsPaused || queue.Waiting.Count == 0 || WorkSpeedOf(building) <= 0f)
        {
            return;
        }

        UnitRecord next = Definitions.GetUnit(queue.Waiting[0]);
        if (!HasRoomFor(building.Side, next.HalfPlaces))
        {
            queue.SetBlock(ProductionBlock.UnitCap, default);
            return;
        }

        GoodAmounts cost = next.BuildCost;
        GoodsContext at = new(building.Id, building.Position);
        if (!Goods.TryCharge(building.Side, at, cost))
        {
            queue.SetBlock(ProductionBlock.MissingGoods, MissingGoods(building.Side, at, cost, queue.Missing));
            return;
        }

        queue.StartNext(SimMath.Max(Definitions.Rules.MinimumProductionSeconds, next.BuildSeconds));
        SizeTrays(building);
    }

    private void CompleteUnitBuild(BuildingState building, ProductionBuildingState queue)
    {
        DefinitionId unit = queue.EndActiveBuild();
        SpawnBeside(building, unit);
    }

    /// <summary>Puts a new <paramref name="unit"/> of <paramref name="building"/>'s Side next to it, with its event.</summary>
    private void SpawnBeside(BuildingState building, DefinitionId unit)
    {
        TryFindSpawnPoint(building, allowFallback: true, out Vector3 position, out float yaw);
        EntityId spawned = SpawnUnit(building.Side, unit, position, yaw);
        _tickEvents.Add(new UnitProduced(_tick, building.Side, position, building.Id, spawned));
    }

    /// <summary>Runs an automatic factory's cycle, or lets its field rest while none runs.</summary>
    private void TickAutomaticFactory(BuildingState building, AutomaticFactoryState cycle, float seconds)
    {
        bool ran = RunAutomaticFactory(building, cycle, seconds);
        building.Works.HasWorked = ran;
        if (!ran && Definitions.GetBuilding(building.Definition).Field is FieldRecord field)
        {
            cycle.Rest(field, seconds);
        }

        if (IsGenerator(building))
        {
            building.Power.Tend(burns: ran && cycle.IsProducing);
        }
    }

    /// <summary>True when a cycle ran this tick.</summary>
    private bool RunAutomaticFactory(BuildingState building, AutomaticFactoryState cycle, float seconds)
    {
        if (!building.IsOperational || ActiveRecipeOf(building) is not FactoryRecipeRecord recipe)
        {
            return false;
        }

        if (cycle.IsSwitching)
        {
            // Real time: a pause, a missing crew, a Crank or an attack doesn't change it.
            cycle.AdvanceSwitch(seconds);
            return false;
        }

        if (building.Works.IsClosed || cycle.IsPaused)
        {
            return false;
        }

        float speed = WorkSpeedOf(building);
        if (speed <= 0f)
        {
            cycle.SetBlock(StandstillOf(building), default);
            return false;
        }

        if (building.Power.IsCold && Mode.Power is PowerRecord power && !TryColdStart(power, building, cycle, recipe))
        {
            return false;
        }

        if (cycle.IsProducing)
        {
            // Someone may have come back to a cycle that stood still.
            cycle.SetBlock(ProductionBlock.None, default);
        }

        if (!cycle.IsProducing && !TryStartCycle(building, cycle))
        {
            return false;
        }

        if (!cycle.Advance(seconds * speed))
        {
            return true;
        }

        FieldRecord? field = Definitions.GetBuilding(building.Definition).Field;
        GoodAmounts outputs = OutputsOf(building, recipe);
        GoodAmounts batch = field != null && cycle.IsTired ? field.TiredHarvestOf(outputs) : outputs;
        if (cycle.TakeSpoiled())
        {
            _tickEvents.Add(new BatchSpoiled(_tick, building.Side, building.Position, building.Id, recipe.MainGood, batch[recipe.MainGood]));
        }
        else
        {
            Deliver(building, batch);
        }

        if (field != null)
        {
            cycle.Tire(field);
        }

        TryStartCycle(building, cycle);
        return true;
    }

    /// <summary>Why <paramref name="building"/> works at no speed at all.</summary>
    private ProductionBlock StandstillOf(BuildingState building) =>
        IsClosedByCard(building) ? ProductionBlock.Stopped
            : IsHeldUp(building) ? ProductionBlock.HeldUp
            : IsMadeInMould(building) ? ProductionBlock.MadeInMould
            : !building.KnowHow.FaultAt.IsNone ? ProductionBlock.FaultyPattern
            : building.KnowHow.RestsForPartner ? ProductionBlock.CrewNextDoor
            : building.Conditions.WorkFactor <= 0f ? ProductionBlock.Resting : StandsWithoutPower(building) ? ProductionBlock.NoPower
            : !HasItsLight(building) ? ProductionBlock.NoLight
            : IsCrewResting(building) ? ProductionBlock.CrewResting : ProductionBlock.NoCrew;

    private bool TryStartCycle(BuildingState building, AutomaticFactoryState cycle)
    {
        if (!IsOpen(building) || cycle.IsPaused || cycle.IsProducing || cycle.IsSwitching || building.Power.IsCold
            || ActiveRecipeOf(building) is not FactoryRecipeRecord recipe)
        {
            return false;
        }

        if (WorkSpeedOf(building) <= 0f)
        {
            cycle.SetBlock(StandstillOf(building), default);
            return false;
        }

        if (!HasRoomForBatch(building, recipe))
        {
            cycle.SetBlock(ProductionBlock.OutTrayFull, default);
            return false;
        }

        if (!TryPayForBatch(building, cycle, recipe))
        {
            return false;
        }

        cycle.Start(SimMath.Max(Definitions.Rules.MinimumProductionSeconds, recipe.CycleSeconds));
        return true;
    }

    /// <summary>A factory left the match: its running Unit build ends, which frees its room in the Unit cap, and its queue empties. Nothing is refunded.</summary>
    private void EndProduction(BuildingState building)
    {
        if (building.ProductionBuilding is not ProductionBuildingState queue)
        {
            return;
        }

        if (queue.HasActiveBuild)
        {
            queue.EndActiveBuild();
        }

        queue.ClearWaiting();
    }

    private bool TryGetLiveFactory(EntityId factory, out BuildingState building, out ProductionBuildingState queue)
    {
        queue = null!;
        if (!_buildingsById.TryGetValue(factory, out building!) || !building.IsAlive || building.ProductionBuilding == null)
        {
            return false;
        }

        queue = building.ProductionBuilding;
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

        // Pass 1 keeps clear of Units; pass 2 allows crowding when the ring is full.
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
                        || (pass == 0 && IsCrowdedByUnits(sampled, 0.95f))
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

    /// <summary>
    /// A point a spawned Unit must reach: the Map's centre, else in front of its Side's HQ. On a Map with a fill, where closed woods may lie over the centre, the HQ comes first.
    /// </summary>
    private bool TryGetReachabilityReference(SideId side, out Vector3 reference) => Settings.Map?.Fill == null
        ? TrySampleNavMesh(Vector3.Zero, 8f, out reference) || TryGetPointAtHq(side, out reference)
        : TryGetPointAtHq(side, out reference) || TrySampleNavMesh(Vector3.Zero, 8f, out reference);

    private bool TryGetPointAtHq(SideId side, out Vector3 reference)
    {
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
        // In closed woods most spots lie in a hole of their own, and a search would go through all the ground there is before it said so.
        if (Settings.Map?.Fill != null && Pathfinder.IslandAt(from) is int island && Pathfinder.IslandAt(to) is int other && island != 0 && other != 0 && island != other)
        {
            return false;
        }

        Vector3[] path = FindPath(from, to);
        return path.Length > 0 && UnitMover.FlatDistance(path[^1], to) <= Definitions.Rules.PathEndpointTolerance;
    }

    private bool IsCrowdedByUnits(Vector3 point, float minDistance)
    {
        foreach (UnitState unit in _units)
        {
            if (unit.IsAlive && UnitMover.FlatDistance(unit.Position, point) < minDistance)
            {
                return true;
            }
        }

        return false;
    }

    private static bool IsInsideRect(Vector3 point, Vector3 center, float halfX, float halfZ) =>
        SimMath.Abs(point.X - center.X) < halfX && SimMath.Abs(point.Z - center.Z) < halfZ;
}
