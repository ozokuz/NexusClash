using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using NexusClash.Simulation.Buildings;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Goods;
using NexusClash.Simulation.Matches;
using NexusClash.Simulation.Orders;
using NexusClash.Simulation.Units;
using NexusClash.Simulation.Weather;

namespace NexusClash.Simulation.Tests.Shared.Scenarios;

/// <summary>
/// The staging steps <see cref="ScenarioBuilder"/> declares, done on a match before its first tick.
/// Buildings go only where <see cref="Match.CheckPlacement"/> finds room, on their HQ's level and a
/// gap clear of every other building, so Workers and Units can still walk between them. Staging
/// sees through Fog of war and pays nothing, so a spot refused only for fog or cost still counts
/// when nothing hidden stands in the way.
/// </summary>
internal static class ScenarioStaging
{
    /// <summary>Ground kept clear round each staged building, as the Bot keeps it.</summary>
    private const float BuildingGap = 2f;
    private const float RingStep = 1f;
    private const int AngleSteps = 24;
    private const float UnitSpacing = 1.4f;

    /// <summary>Plays <paramref name="match"/> with a Weather cycle on until its next Map event is open, with as little waiting between its Rumour and its Call as there can be.</summary>
    public static void CallNextEvent(Match match)
    {
        match.StageWeather(WeatherPhase.Omen, 60f, match.Weather!.Number);
        RunUntil(match, () => match.CurrentEvent is { } next && match.Tick >= next.RumourAt, 400);
        match.StageWeather(WeatherPhase.Storm, 2f, match.Weather.Number);
        RunUntil(match, () => match.CurrentEvent?.Contest != null, 700);
    }

    private static void RunUntil(Match match, Func<bool> isThere, int seconds)
    {
        for (int tick = 0; !isThere(); tick++)
        {
            if (tick == seconds * TickRate.TicksPerSecond)
            {
                throw new InvalidOperationException("No Map event came.");
            }

            match.Step();
        }
    }

    public static void SetGoods(Match match, SideId side, GoodAmounts goods)
    {
        if (!match.Goods.TryCharge(side, GoodsContext.SideWide, match.Goods.Available(side, GoodsContext.SideWide)))
        {
            throw new InvalidOperationException($"Could not empty {side}'s Goods.");
        }

        match.Goods.Deposit(side, GoodsContext.SideWide, goods);
    }

    public static EntityId AddNearHq(Match match, SideId side, DefinitionId building, bool finished, float reach = 30f, float from = 0f) =>
        TryAddNearHq(match, side, building, finished, reach, from) ?? throw new InvalidOperationException($"No room for {side}'s {building} beside its HQ.");

    /// <summary>The same, or null where there is no room.</summary>
    public static EntityId? TryAddNearHq(Match match, SideId side, DefinitionId building, bool finished, float reach = 30f, float from = 0f)
    {
        BuildingState hq = HqOf(match, side);
        float start = Math.Max(from, (Math.Max(hq.Footprint.X, hq.Footprint.Y) * 0.5f) + BuildingGap + 1f);
        Vector3? spot = FindSpot(match, side, building, hq.Position, start, start + reach, hq.Position.Y, TowardCentre(hq.Position))
            // The hills of a Map whose low ground closes are soon full, so there the rest stands lower.
            ?? (match.HasTimedGround ? FindSpot(match, side, building, hq.Position, start, start + reach, level: null, TowardCentre(hq.Position)) : null);
        return spot is Vector3 found ? match.AddBuilding(side, building, found, underConstruction: !finished) : null;
    }

    /// <summary>Stands a finished <paramref name="building"/> as near as there is room to one of <paramref name="side"/>'s HQs and Depots, where that one's haulers serve it.</summary>
    public static EntityId AddNearDepot(Match match, SideId side, DefinitionId building)
    {
        float reach = match.Mode.Stores!.DepotReach;
        for (float within = reach * 0.5f; within <= reach; within += 2f)
        {
            foreach (BuildingState depot in match.Buildings.Where(at => at.Side == side && match.Stores!.At(at.Id)?.Depot != null))
            {
                float start = (Math.Max(depot.Footprint.X, depot.Footprint.Y) * 0.5f) + BuildingGap + 1f;
                if (FindSpot(match, side, building, depot.Position, start, within, depot.Position.Y, TowardCentre(depot.Position)) is Vector3 spot)
                {
                    return match.AddBuilding(side, building, spot);
                }
            }
        }

        throw new InvalidOperationException($"No room for {side}'s {building} beside a Depot.");
    }

    public static EntityId AddStation(Match match, SideId side, DefinitionId good, int workers)
    {
        BuildingState hq = HqOf(match, side);
        DefinitionId station = StationFor(match, good);
        float range = match.Definitions.Rules.ResourceStationDepositRange;
        foreach (DepositState deposit in match.Deposits
            .Where(d => d.Good == good && d.RemainingYield > 0)
            .OrderBy(d => IsOnLevel(d) ? 0 : 1).ThenBy(d => Horizontal(d.Position, hq.Position)))
        {
            Vector3 towardHq = hq.Position - deposit.Position;
            if (FindSpot(match, side, station, deposit.Position, 2.5f, range - 2f, IsOnLevel(deposit) ? hq.Position.Y : deposit.Position.Y, towardHq) is Vector3 spot)
            {
                EntityId id = match.AddBuilding(side, station, spot);
                AssignWorkers(match, side, id, workers);
                return id;
            }
        }

        throw new InvalidOperationException($"No room for {side}'s {station} by any {good} Deposit.");

        // Where low ground closes by a clock, an HQ stands above nearly all there is.
        bool IsOnLevel(DepositState deposit) => MathF.Abs(match.GroundHeightAt(deposit.Position) - hq.Position.Y) < 0.1f;
    }

    public static IReadOnlyList<EntityId> SpawnNearHq(Match match, SideId side, DefinitionId unit, int count, bool loaded, SideId besideHqOf)
    {
        BuildingState hq = HqOf(match, besideHqOf);
        return SpawnNear(match, side, unit, count, hq.Position, (Math.Max(hq.Footprint.X, hq.Footprint.Y) * 0.5f) + 2f, loaded);
    }

    /// <summary>Stands <paramref name="count"/> of <paramref name="unit"/> in rings round <paramref name="around"/>, the first <paramref name="start"/> metres away, on its level.</summary>
    public static IReadOnlyList<EntityId> SpawnNear(Match match, SideId side, DefinitionId unit, int count, Vector3 around, float start, bool loaded = false)
    {
        Vector3 forward = TowardCentre(around);
        List<EntityId> spawned = new();
        for (float radius = start; spawned.Count < count && radius < start + 30f; radius += UnitSpacing)
        {
            foreach (Vector3 point in Ring(around, radius, forward))
            {
                if (spawned.Count == count)
                {
                    break;
                }

                if (!match.TrySampleNavMesh(point, 0.5f, out Vector3 sampled))
                {
                    continue;
                }

                sampled.Y = match.GroundHeightAt(sampled);
                if (MathF.Abs(sampled.Y - match.GroundHeightAt(around)) < 0.1f
                    && !match.Units.Any(r => r.IsAlive && Horizontal(r.Position, sampled) < UnitSpacing))
                {
                    float yaw = (float)SimMath.Atan2(forward.X, forward.Z);
                    EntityId id = match.SpawnUnit(side, unit, sampled, yaw);
                    if (loaded && match.GetUnit(id).Weapon is { } combat)
                    {
                        match.SetAmmo(id, combat.MagazineCapacity);
                    }

                    spawned.Add(id);
                }
            }
        }

        if (spawned.Count < count)
        {
            throw new InvalidOperationException($"No room for {count} of {side}'s {unit} near {around}.");
        }

        return spawned;
    }

    /// <summary>
    /// Queues <paramref name="side"/>'s order assigning <paramref name="count"/> Workers to
    /// <paramref name="station"/> for the first tick: idle Workers not yet given one, then new ones.
    /// </summary>
    private static void AssignWorkers(Match match, SideId side, EntityId station, int count)
    {
        if (count <= 0)
        {
            return;
        }

        HashSet<EntityId> taken = [.. match.PendingOrders.SelectMany(order => order.Order.Units)];
        List<EntityId> workers = [.. match.Units
            .Where(r => r.IsAlive && r.Side == side && r.Gathering != null && !taken.Contains(r.Id) && match.IsUnitIdle(r.Id))
            .OrderBy(r => r.Id.Value)
            .Select(r => r.Id)
            .Take(count)];
        if (workers.Count < count)
        {
            workers.AddRange(SpawnNearHq(match, side, WorkerDefinition(match), count - workers.Count, loaded: false, side));
        }

        match.Submit(side, MatchOrder.ForUnits(MatchOrderKind.AssignWorker, side, workers, station));
    }

    /// <summary>
    /// The first spot from <paramref name="around"/>, ring by ring outwards and on each ring from
    /// <paramref name="preferred"/> round both ways, where <paramref name="building"/> may be placed on
    /// ground at <paramref name="level"/>, clear of every other building by the gap.
    /// </summary>
    private static Vector3? FindSpot(Match match, SideId side, DefinitionId building, Vector3 around, float minRadius, float maxRadius, float? level, Vector3 preferred)
    {
        BuildingRecord record = match.Definitions.GetBuilding(building);
        for (float radius = minRadius; radius <= maxRadius; radius += RingStep)
        {
            foreach (Vector3 point in Ring(around, radius, preferred))
            {
                // The placement check costs far more than the others on a large Map, so it comes last.
                BuildPlacement placement = match.BuildGrid.Near(record, point);
                Vector3 center = match.BuildGrid.CenterOf(record, placement);
                if (!KeepsClear(match, record, center) || !HasRoom(match, record, center))
                {
                    continue;
                }

                PlacementCheck check = match.CheckPlacement(side, building, placement);
                if (check.Rejection is PlacementRejection.None or PlacementRejection.InFogOfWar or PlacementRejection.InsufficientResources
                    && (level is not float wanted || MathF.Abs(check.Position.Y - wanted) < 0.1f))
                {
                    return check.Position;
                }
            }
        }

        return null;
    }

    /// <summary>
    /// The points of a ring, from the <paramref name="preferred"/> direction round both ways. Its angles
    /// go through <see cref="SimMath"/>'s double functions: MathF's round differently between C library
    /// versions, which would stage a match differently on CI than on a developer's machine.
    /// </summary>
    private static IEnumerable<Vector3> Ring(Vector3 around, float radius, Vector3 preferred)
    {
        float baseAngle = preferred.LengthSquared() > 0.01f ? (float)SimMath.Atan2(preferred.Z, preferred.X) : 0f;
        for (int i = 0; i < AngleSteps; i++)
        {
            // 0, +1, -1, +2, -2, … steps from the preferred direction.
            int step = (i + 1) / 2 * (i % 2 == 1 ? 1 : -1);
            float angle = baseAngle + (step * MathF.Tau / AngleSteps);
            yield return around + new Vector3((float)SimMath.Cos(angle) * radius, 0f, (float)SimMath.Sin(angle) * radius);
        }
    }

    internal static bool KeepsClear(Match match, BuildingRecord record, Vector3 at)
    {
        foreach (BuildingState other in match.Buildings)
        {
            if (!other.IsAlive)
            {
                continue;
            }

            float gapX = MathF.Abs(other.Position.X - at.X) - ((other.Footprint.X + record.WidthCells) * 0.5f);
            float gapZ = MathF.Abs(other.Position.Z - at.Z) - ((other.Footprint.Y + record.DepthCells) * 0.5f);
            if (gapX < BuildingGap && gapZ < BuildingGap)
            {
                return false;
            }
        }

        return true;
    }

    /// <summary>
    /// No Unit, Deposit or Obstacle within the footprint and the placement padding: what
    /// <see cref="Match.CheckPlacement"/> checks past the fog, here for everything, seen or not.
    /// </summary>
    internal static bool HasRoom(Match match, BuildingRecord record, Vector3 at)
    {
        MatchRulesRecord rules = match.Definitions.Rules;
        float halfX = record.WidthCells * 0.5f;
        float halfZ = record.DepthCells * 0.5f;
        Vector2 deposit = match.Settings.ClusterDepositFootprint;
        return !match.Units.Any(r => r.IsAlive && Within(r.Position, at, halfX + rules.PlacementUnitClearancePadding + 0.5f, halfZ + rules.PlacementUnitClearancePadding + 0.5f))
            && !match.Deposits.Any(d => !d.IsDepleted
                && Within(d.Position, at, halfX + (deposit.X * 0.5f) + rules.PlacementDepositClearancePadding, halfZ + (deposit.Y * 0.5f) + rules.PlacementDepositClearancePadding))
            && !(match.Map?.Obstacles.Any(o => Within(o.GroundCenter, at,
                halfX + (o.Size.X * 0.5f) + rules.PlacementObstacleClearancePadding, halfZ + (o.Size.Z * 0.5f) + rules.PlacementObstacleClearancePadding)) ?? false);
    }

    private static bool Within(Vector3 point, Vector3 center, float reachX, float reachZ) =>
        MathF.Abs(point.X - center.X) < reachX && MathF.Abs(point.Z - center.Z) < reachZ;

    private static BuildingState HqOf(Match match, SideId side) => match.GetBuilding(match.StartingHqOf(side));

    private static DefinitionId StationFor(Match match, DefinitionId good) =>
        match.Definitions.Buildings.First(b => b.StationGood == new DefinitionId(good.ToString().ToLowerInvariant())).Id;

    private static DefinitionId WorkerDefinition(Match match) => match.Definitions.Units.First(r => r.Gathering != null).Id;

    private static Vector3 TowardCentre(Vector3 from) => new(-from.X, 0f, -from.Z);

    private static float Horizontal(Vector3 a, Vector3 b) => Vector2.Distance(new Vector2(a.X, a.Z), new Vector2(b.X, b.Z));
}
