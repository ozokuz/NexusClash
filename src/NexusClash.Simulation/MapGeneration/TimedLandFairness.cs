using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using NexusClash.Simulation.Definitions;

namespace NexusClash.Simulation.MapGeneration;

/// <summary>
/// The fairness checks of a Map with timed ground, once for every state its clock and its Storms bring. In each of them open ground joins all HQs, they have about as much open room round them and about as far to their enemies, and the nearest
/// Deposit that is open then is about as far from each. Every Deposit that the clock ever opens has an open way to it then.
/// </summary>
internal static class TimedLandFairness
{
    public static MapFailure Judge(MapDraft draft)
    {
        if (draft.Rules.TimedLand is not TimedLandRules timed)
        {
            return MapFailure.None;
        }

        MapGenerationRules rules = draft.Rules;
        bool[] reached = new bool[draft.Clusters.Count];
        foreach (int closed in timed.States)
        {
            MapTerrain open = draft.Terrain.While(closed);
            GroundDistanceField[] walks = [.. draft.Sides.Select(side => GroundDistanceField.From(open, draft.HqCell(side), MapFairness.SolidFootprints(draft, side)))];
            List<List<float>> enemies = [];
            foreach (SideId side in draft.Sides)
            {
                if (draft.Sides.Any(other => other != side && float.IsInfinity(walks[(int)side].ApproachMeters(draft.HqPosition(other), rules.HqFootprint, rules.InteractionReach))))
                {
                    return "Closed ground cuts an HQ off.";
                }

                enemies.Add([.. MatchFormats.EnemiesOf(rules.Format, side).Select(enemy => walks[(int)side].ApproachMeters(draft.HqPosition(enemy), rules.HqFootprint, rules.InteractionReach)).Order()]);
            }

            if (!MapFairness.WithinShare([.. draft.Sides.Select(side => (float)MapFairness.CountBuildableCells(draft, side, walks[(int)side], cell => !draft.Terrain.IsClosed(cell, closed)))], rules.BuildableAreaTolerance))
            {
                return MapFairness.UnfairRoom;
            }

            int ranks = MatchFormats.IsFreeForAll(rules.Format) ? 1 : enemies[0].Count;
            if (Enumerable.Range(0, ranks).Any(rank => !MapFairness.WithinShare(enemies.ConvertAll(list => list[rank]), rules.EnemyHqDistanceTolerance)))
            {
                return "One side's enemy HQs are much closer than another's while ground is closed.";
            }

            foreach (RawResourceRules raw in rules.RawResources)
            {
                // What lies in channels is gone for a few announced minutes, for one Side sooner than for another: only what everybody starts with has to be as near then.
                if (timed.Land.Channels != null && closed != 0 && !raw.FormsStarterClusters)
                {
                    continue;
                }

                if (!IsNearestFair(draft, raw.Good, closed, walks, reached))
                {
                    return new RawResourceFailure(RawResourceFailureKind.UnfairDistance, raw.Good);
                }
            }
        }

        return reached.All(isReached => isReached) ? MapFailure.None : "No way leads to some Deposits while they are open.";
    }

    private static bool IsNearestFair(MapDraft draft, DefinitionId good, int closed, GroundDistanceField[] walks, bool[] reached)
    {
        float[] nearest = [.. walks.Select(_ => float.PositiveInfinity)];
        for (int i = 0; i < draft.Clusters.Count; i++)
        {
            GeneratedCluster cluster = draft.Clusters[i];
            if (cluster.Good != good)
            {
                continue;
            }

            bool isReached = true;
            foreach (Vector3 deposit in cluster.Deposits)
            {
                bool isOpen = !draft.Terrain.IsAreaClosed(deposit, draft.Rules.DepositFootprint.X * 0.5f, draft.Rules.DepositFootprint.Y * 0.5f, closed);
                for (int side = 0; side < walks.Length; side++)
                {
                    float way = isOpen ? walks[side].ApproachMeters(deposit, draft.Rules.DepositFootprint, draft.Rules.InteractionReach) : float.PositiveInfinity;
                    nearest[side] = SimMath.Min(nearest[side], way);
                    isReached &= !float.IsInfinity(way);
                }
            }

            reached[i] |= isReached;
        }

        return nearest.All(float.IsInfinity) || nearest.Max() - nearest.Min() <= draft.Rules.NearestGoodTolerance;
    }
}
