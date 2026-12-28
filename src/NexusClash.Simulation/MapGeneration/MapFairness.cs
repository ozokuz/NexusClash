using System;
using System.Collections.Generic;
using System.Diagnostics.CodeAnalysis;
using System.Linq;

using System.Numerics;
using NexusClash.Simulation.Definitions;

namespace NexusClash.Simulation.MapGeneration;

/// <summary>The ground distance to the nearest Deposit of one Raw resource, in metres; infinite when the Map has none.</summary>
public readonly record struct NearestDeposit(DefinitionId Good, float Distance);

/// <summary>
/// One Side's fairness measurements: ground distance to its nearest Deposit of each Raw resource and
/// to its nearest enemy HQ, and buildable area.
/// </summary>
public sealed record SideFairness(SideId Side, ValueList<NearestDeposit> NearestDeposits, IReadOnlyList<float> EnemyHqDistances, int BuildableCells)
{
    /// <summary>Ground distance to the nearest enemy HQ.</summary>
    public float NearestEnemyHq => EnemyHqDistances.Count > 0 ? EnemyHqDistances[0] : float.PositiveInfinity;
}

/// <summary>What the fairness checks measured on a Map for each Side, and why it failed (<see cref="MapFailure.None"/> when it passed).</summary>
public sealed record FairnessReport(IReadOnlyList<SideFairness> Sides, bool EveryClusterReachable, MapFailure Failure)
{
    public bool Passed => Failure.IsNone;
}

/// <summary>
/// The fairness and validity checks (ADR 0008), across every Side: the HQs are joined by ground; a
/// Worker of every Side can walk up to every Deposit; every Side's nearest Deposit of each
/// Raw resource is about as far by ground; the buildable flat area around each HQ is about as large; and each
/// Side's equivalent enemy HQs are about as far by ground (<see cref="EnemyHqPairsWithinShare"/>). Ground paths are
/// the ones a Unit walks on the navmesh (<see cref="GroundDistanceField"/>): they follow Ramps,
/// never cross Cliffs or squeeze through gaps narrower than a Unit, and go around the Deposits
/// and the other HQs. A Deposit or HQ counts as reached once a Worker stands within its
/// interaction reach of the edge. Buildable area leaves out Ramps and Cliff edges. Tolerances come
/// from the rules.
/// </summary>
public static class MapFairness
{
    /// <summary>Why a Map fails whose HQs don't have about as much room to build.</summary>
    internal const string UnfairRoom = "One HQ has much less room to build than another.";

    public static FairnessReport Evaluate(MapDraft draft)
    {
        MapGenerationRules rules = draft.Rules;
        IReadOnlyList<SideId> sides = draft.Sides;
        List<GroundDistanceField> walks = new(sides.Count);
        foreach (SideId side in sides)
        {
            walks.Add(GroundDistanceField.From(draft.Terrain, draft.HqCell(side), SolidFootprints(draft, side)));
        }

        bool hqsJoined = true;
        for (int i = 0; i < sides.Count; i++)
        {
            foreach (SideId other in sides)
            {
                if (other != sides[i] && float.IsInfinity(Approach(draft, walks[i], draft.HqPosition(other), rules.HqFootprint)))
                {
                    hqsJoined = false;
                }
            }
        }

        bool reachable = EveryClusterReachable(draft, walks);
        List<SideFairness> measured = new(sides.Count);
        for (int i = 0; i < sides.Count; i++)
        {
            measured.Add(Measure(draft, sides[i], walks[i]));
        }

        MapFailure failure = MapFailure.None;
        if (!hqsJoined)
        {
            failure = "The HQs aren't joined by ground.";
        }
        else if (!reachable)
        {
            failure = "A Cluster can't be reached from every HQ.";
        }
        else if (!NearestDepositsWithinTolerance(measured, rules, out RawResourceRules? unfair))
        {
            failure = new RawResourceFailure(RawResourceFailureKind.UnfairDistance, unfair.Good);
        }
        else if (!WithinShare(measured.ConvertAll(m => (float)m.BuildableCells), rules.BuildableAreaTolerance))
        {
            failure = UnfairRoom;
        }
        else if (!EnemyHqPairsWithinShare(measured, rules.Format, rules.EnemyHqDistanceTolerance))
        {
            failure = "One side's enemy HQs are much closer than another's.";
        }

        return new FairnessReport(measured, reachable, failure);
    }

    /// <summary>
    /// True when every HQ has about as much room to build on the bare ground. Obstacles and Clusters only take from it, so HQs that differ too much here are hardly ever fair on the finished Map, and are given up before all the
    /// work of making it.
    /// </summary>
    internal static bool HasFairRoom(MapDraft draft) =>
        WithinShare([.. draft.Sides.Select(side => (float)CountBuildableCells(draft, side, draft.FieldFor(side)))], draft.Rules.BuildableAreaTolerance);

    /// <summary>
    /// The ground no Unit walks through on its way out from <paramref name="own"/> HQ: every
    /// Deposit and every other HQ. A side's Units leave from all round their own HQ, so its
    /// field starts at the HQ's centre rather than at one edge.
    /// </summary>
    /// <param name="withClosed">False for a match in which people walk over what stands on the closed places.</param>
    internal static List<GroundRect> SolidFootprints(MapDraft draft, SideId own, bool withClosed = true)
    {
        List<GroundRect> solids = new();
        foreach (GeneratedCluster cluster in draft.Clusters)
        {
            foreach (Vector3 deposit in cluster.Deposits)
            {
                solids.Add(Footprint(deposit, draft.Rules.DepositFootprint));
            }
        }

        foreach (SideId side in draft.Sides)
        {
            if (side != own)
            {
                solids.Add(Footprint(draft.HqPosition(side), draft.Rules.HqFootprint));
            }
        }

        solids.AddRange(draft.Reserved.Where(place => withClosed && place.WayRound > 0f).Select(place => Footprint(place.Position, place.Size)));
        return solids;
    }

    private static GroundRect Footprint(Vector3 center, Vector2 size) => new(center.X - size.X * 0.5f, center.Z - size.Y * 0.5f, size);

    private static float Approach(MapDraft draft, GroundDistanceField field, Vector3 center, Vector2 footprint)
    {
        return field.ApproachMeters(center, footprint, draft.Rules.InteractionReach);
    }

    private static bool EveryClusterReachable(MapDraft draft, List<GroundDistanceField> walks)
    {
        foreach (GeneratedCluster cluster in draft.Clusters)
        {
            foreach (Vector3 deposit in cluster.Deposits)
            {
                foreach (GroundDistanceField walk in walks)
                {
                    if (float.IsInfinity(Approach(draft, walk, deposit, draft.Rules.DepositFootprint)))
                    {
                        return false;
                    }
                }
            }
        }

        return true;
    }

    private static bool NearestDepositsWithinTolerance(List<SideFairness> sides, MapGenerationRules rules, [NotNullWhen(false)] out RawResourceRules? unfair)
    {
        for (int i = 0; i < rules.RawResources.Count; i++)
        {
            float nearest = float.PositiveInfinity;
            float furthest = float.NegativeInfinity;
            foreach (SideFairness side in sides)
            {
                nearest = SimMath.Min(nearest, side.NearestDeposits[i].Distance);
                furthest = SimMath.Max(furthest, side.NearestDeposits[i].Distance);
            }

            if (float.IsInfinity(nearest) && float.IsInfinity(furthest))
            {
                continue;
            }

            if (float.IsInfinity(furthest) || furthest - nearest > rules.NearestGoodTolerance)
            {
                unfair = rules.RawResources[i];
                return false;
            }
        }

        unfair = null;
        return true;
    }

    /// <summary>True when the smallest of <paramref name="values"/> falls short of the largest by at most <paramref name="tolerance"/> of it.</summary>
    internal static bool WithinShare(List<float> values, float tolerance)
    {
        float larger = 0f;
        float smaller = float.PositiveInfinity;
        foreach (float value in values)
        {
            larger = SimMath.Max(larger, value);
            smaller = SimMath.Min(smaller, value);
        }

        return larger == 0f || smaller >= larger * (1f - tolerance);
    }

    /// <summary>
    /// True when equivalent pairs of enemy HQs are about as far apart. In 2v2 that is every
    /// cross-Team pair: each Side's nearer enemy HQ against every other Side's nearer one, and its
    /// farther against theirs. In 1v1 there is one pair. In FFA only each Side's nearest enemy HQ is
    /// compared: no layout of three HQs on an Hourglass has every pair about as long (one HQ always
    /// stands alone in a lobe or two stand at the ends), so comparing every pair would leave FFA
    /// without Hourglass Maps (ADR 0008).
    /// </summary>
    private static bool EnemyHqPairsWithinShare(List<SideFairness> sides, MatchFormat format, float tolerance)
    {
        int ranks = sides.Count == 0 ? 0 : MatchFormats.IsFreeForAll(format) ? 1 : sides[0].EnemyHqDistances.Count;
        for (int rank = 0; rank < ranks; rank++)
        {
            if (!WithinShare(sides.ConvertAll(side => side.EnemyHqDistances[rank]), tolerance))
            {
                return false;
            }
        }

        return true;
    }

    private static SideFairness Measure(MapDraft draft, SideId side, GroundDistanceField field)
    {
        List<float> enemyHqs = new();
        foreach (SideId enemy in MatchFormats.EnemiesOf(draft.Rules.Format, side))
        {
            enemyHqs.Add(draft.FieldFor(side).MetersAt(draft.HqCell(enemy)));
        }

        enemyHqs.Sort();

        return new SideFairness(
            side,
            [.. draft.Rules.RawResources.Select(resource => new NearestDeposit(resource.Good, Nearest(draft, field, resource.Good)))],
            enemyHqs,
            CountBuildableCells(draft, side, field));
    }

    private static float Nearest(MapDraft draft, GroundDistanceField field, DefinitionId good)
    {
        float nearest = float.PositiveInfinity;
        foreach (GeneratedCluster cluster in draft.Clusters)
        {
            if (cluster.Good != good)
            {
                continue;
            }

            foreach (Vector3 deposit in cluster.Deposits)
            {
                nearest = SimMath.Min(nearest, Approach(draft, field, deposit, draft.Rules.DepositFootprint));
            }
        }

        return nearest;
    }

    /// <param name="isOpen">Which cells count besides, when something else stands on the Map.</param>
    internal static int CountBuildableCells(MapDraft draft, SideId side, GroundDistanceField field, Func<int, bool>? isOpen = null)
    {
        MapTerrain terrain = draft.Terrain;
        int radiusCost = (int)(draft.Rules.BuildableAreaRadius * GroundDistanceField.StraightCost);
        Vector3 hq = draft.HqPosition(side);
        Vector2 hqHalf = draft.Rules.HqFootprint * 0.5f + Vector2.One;
        List<Vector3> deposits = new();
        foreach (GeneratedCluster cluster in draft.Clusters)
        {
            deposits.AddRange(cluster.Deposits);
        }

        float depositSqr = draft.Rules.BuildableDepositClearance * draft.Rules.BuildableDepositClearance;
        int count = 0;
        for (int i = 0; i < terrain.CellCount; i++)
        {
            int cost = field.CostAt(i);
            if (cost > radiusCost || isOpen?.Invoke(i) == false || terrain.FlatDistanceMeters(i) < draft.Rules.BuildableEdgeClearance)
            {
                continue;
            }

            Vector3 centre = terrain.CellCenter(i);
            if (SimMath.Abs(centre.X - hq.X) < hqHalf.X && SimMath.Abs(centre.Z - hq.Z) < hqHalf.Y)
            {
                continue;
            }

            bool nearDeposit = false;
            foreach (Vector3 deposit in deposits)
            {
                if (SimMath.LengthSquared(new Vector2(centre.X - deposit.X, centre.Z - deposit.Z)) < depositSqr)
                {
                    nearDeposit = true;
                    break;
                }
            }

            if (!nearDeposit)
            {
                count++;
            }
        }

        return count;
    }
}
