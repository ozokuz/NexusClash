using System;
using System.Collections.Generic;
using Godot;
using NexusClash.Match;
using NexusClash.Systems.Goods;

namespace NexusClash.World.MapGeneration;

/// <summary>
/// Rule-based Cluster stage (#104). Places each Side's guaranteed Starter Wood and Ore Clusters
/// within easy reach of its HQ, then places the remaining Wood, Ore and Crystal Clusters biased by
/// <see cref="MapSettings.ClusterSpread"/> (0 toward the HQs, 1 toward the contested middle).
/// Clusters go in sets of one per Side at matching ground distances, so every Side gets the same
/// share; a remainder that doesn't fill a set goes in the middle, about as far from every HQ. When
/// <see cref="MapSettings.CrystalPrefersHighGround"/> is set and the terrain has raised Elevation
/// levels (<see cref="MapDraft.CellElevation"/>), Crystal Clusters prefer High ground first and
/// fall back to lower ground only when no High-ground spot fits. Deposits keep clear of Cliffs and
/// Ramps (<see cref="MapTerrain.FlatDistanceMeters"/>), each Cluster's Deposits share one
/// Elevation level, and every Cluster leaves room for its Resource Station on that level
/// (<see cref="StationRoom"/>, #114). Deposits sit on the ground. Every random draw comes from
/// <see cref="MapRandom"/>, and requested counts that cannot fit fail cleanly.
/// </summary>
public static partial class ClusterPlacement
{
    // Search effort and a numerical floor, not tuning: how many tries a pair or a Deposit gets
    // before this attempt gives up (the retry budget then re-rolls the Map).
    private const int MaxPairAttempts = 48;
    private const int MaxDepositAttemptsPerSlot = 32;
    private const double MinCandidateWeight = 1e-6;

    public static bool TryPlace(MapDraft draft, MapRandom random, out string failure)
    {
        MapSettings settings = draft.Settings;
        int starters = settings.StarterClustersPerSide;
        int sides = draft.HqCells.Count;
        int remainingWood = settings.WoodClusters - starters * sides;
        int remainingOre = settings.OreClusters - starters * sides;
        int remainingCrystal = settings.CrystalClusters;

        Placement placement = new(draft, random);
        for (int i = 0; i < starters; i++)
        {
            if (!placement.TryPlaceStarterSet(RawResourceType.Wood))
            {
                return Fail("No room for every Starter Wood Cluster.", out failure);
            }
        }

        for (int i = 0; i < starters; i++)
        {
            if (!placement.TryPlaceStarterSet(RawResourceType.Ore))
            {
                return Fail("No room for every Starter Ore Cluster.", out failure);
            }
        }

        bool preferHighGround = settings.CrystalPrefersHighGround && placement.HasHighGround;
        if (!placement.TryPlaceRemaining(RawResourceType.Crystal, remainingCrystal, preferHighGround))
        {
            return Fail("No room for every Crystal Cluster.", out failure);
        }

        if (!placement.TryPlaceRemaining(RawResourceType.Wood, remainingWood, preferHighGround: false))
        {
            return Fail("No room for every Wood Cluster.", out failure);
        }

        if (!placement.TryPlaceRemaining(RawResourceType.Ore, remainingOre, preferHighGround: false))
        {
            return Fail("No room for every Ore Cluster.", out failure);
        }

        // A later Cluster's Deposits can take the room an earlier Cluster left for its Station.
        if (!placement.EveryClusterHasStationRoom())
        {
            return Fail("A Cluster has no room for its Resource Station.", out failure);
        }

        failure = string.Empty;
        return true;
    }

    private static bool Fail(string reason, out string failure)
    {
        failure = reason;
        return false;
    }

    /// <summary>One attempt's placement state: candidate cells, High-ground cells, placed centres and Deposits.</summary>
    private sealed partial class Placement
    {
        private readonly MapDraft draft;
        private readonly MapRandom random;
        private readonly MapTerrain terrain;
        private readonly IReadOnlyList<GroundDistanceField> fields;
        private readonly IReadOnlyList<SideId> sides;
        private readonly List<int> candidates = new();
        private readonly List<int> highGroundCandidates = new();
        private readonly List<Vector3> centres = new();
        private readonly List<Vector3> deposits = new();
        private readonly int pairToleranceCost;
        private readonly int baseElevation;
        private readonly double spreadTarget;
        private readonly MapGenerationRules rules;

        public Placement(MapDraft draft, MapRandom random)
        {
            this.draft = draft;
            this.random = random;
            terrain = draft.Terrain;
            rules = draft.Rules;
            fields = draft.HqFields;
            sides = draft.Sides;
            float toleranceMeters = Math.Min(rules.ClusterPairTolerance, Math.Max(1f, rules.NearestGoodTolerance));
            pairToleranceCost = (int)(toleranceMeters * GroundDistanceField.StraightCost);
            spreadTarget = rules.ClusterSpreadMinTarget + (1.0 - rules.ClusterSpreadMinTarget) * draft.Settings.ClusterSpread;

            float edgeCost = draft.Rules.ClusterEdgeInset * GroundDistanceField.StraightCost;
            int minElevation = int.MaxValue;
            int maxElevation = int.MinValue;
            for (int i = 0; i < terrain.CellCount; i++)
            {
                if (!terrain.IsWalkable(i) || terrain.EdgeDistanceCost(i) < edgeCost
                    || terrain.FlatDistanceMeters(i) < rules.DepositCliffClearance
                    || !IsReachableFromEveryHq(i)
                    || IsNearHq(terrain.CellCenter(i), draft.Rules.ClusterHqClearance))
                {
                    continue;
                }

                candidates.Add(i);
                int elevation = draft.CellElevation(i);
                if (elevation < minElevation)
                {
                    minElevation = elevation;
                }

                if (elevation > maxElevation)
                {
                    maxElevation = elevation;
                }
            }

            if (candidates.Count > 0 && maxElevation > minElevation)
            {
                baseElevation = minElevation;
                foreach (int cell in candidates)
                {
                    if (draft.CellElevation(cell) > baseElevation)
                    {
                        highGroundCandidates.Add(cell);
                    }
                }
            }
        }

        public bool HasHighGround => highGroundCandidates.Count > 0;

        public bool EveryClusterHasStationRoom()
        {
            foreach (GeneratedCluster cluster in draft.Clusters)
            {
                if (!HasStationRoom(cluster.Deposits, null))
                {
                    return false;
                }
            }

            return true;
        }

        private bool HasStationRoom(IReadOnlyList<Vector3> cluster, List<Vector3>? pending)
        {
            List<Vector3> all = new(deposits);
            all.AddRange(cluster);
            if (pending != null)
            {
                all.AddRange(pending);
            }

            return StationRoom.Exists(terrain, rules, cluster, all, IsReachableFromEveryHq);
        }

        private bool IsReachableFromEveryHq(int cell)
        {
            foreach (GroundDistanceField field in fields)
            {
                if (!field.IsReachable(cell))
                {
                    return false;
                }
            }

            return true;
        }

        private void Commit(GeneratedCluster cluster, int centreCell)
        {
            centres.Add(terrain.CellCenter(centreCell));
            deposits.AddRange(cluster.Deposits);

            // Spacing above works on the base plane; the Map's Deposits stand on the ground.
            List<Vector3> grounded = new(cluster.Deposits.Count);
            foreach (Vector3 deposit in cluster.Deposits)
            {
                grounded.Add(terrain.OnGround(deposit));
            }

            draft.AddCluster(cluster with { Deposits = grounded });
        }

        private int RollDepositCount(RawResourceType type)
        {
            DepositCountRange range = draft.Rules.DepositsFor(type);
            return random.Next(Math.Max(1, range.Min), Math.Max(range.Min, range.Max) + 1);
        }

        private List<int> Spaced(List<int> cells)
        {
            List<int> spaced = new(cells.Count);
            foreach (int cell in cells)
            {
                if (IsSpaced(terrain.CellCenter(cell)))
                {
                    spaced.Add(cell);
                }
            }

            return spaced;
        }

        private bool IsSpaced(Vector3 centre)
        {
            float minSqr = draft.Rules.ClusterSpacing * draft.Rules.ClusterSpacing;
            foreach (Vector3 other in centres)
            {
                if (centre.DistanceSquaredTo(other) < minSqr)
                {
                    return false;
                }
            }

            return true;
        }

        private bool IsNearHq(Vector3 position, float distance)
        {
            float sqr = distance * distance;
            foreach (SideId side in sides)
            {
                Vector3 hq = draft.HqPosition(side);
                hq.Y = position.Y;
                if (position.DistanceSquaredTo(hq) < sqr)
                {
                    return true;
                }
            }

            return false;
        }

        private List<Vector3> Scatter(RawResourceType type, int anchorCell, int count, List<Vector3>? pending)
        {
            Vector3 anchor = terrain.CellCenter(anchorCell);
            int anchorElevation = draft.CellElevation(anchorCell);
            float radius = rules.ClusterRadiusFor(type);
            List<Vector3> placed = new(count);
            for (int slot = 0; slot < count; slot++)
            {
                bool found = false;
                for (int attempt = 0; attempt < MaxDepositAttemptsPerSlot && !found; attempt++)
                {
                    Vector3 candidate = slot == 0
                        ? Offset(anchor, attempt == 0 ? 0.0 : Math.Sqrt(random.NextDouble()) * Math.Min(1.5, radius * 0.35))
                        : Offset(placed[random.Next(0, placed.Count)], random.Range(rules.DepositStepMin, rules.DepositStepMax));
                    if (slot > 0 && candidate.DistanceSquaredTo(anchor) > radius * radius)
                    {
                        candidate = Offset(anchor, Math.Sqrt(random.NextDouble()) * radius);
                    }

                    if (IsDepositValid(candidate, anchorElevation, placed, pending))
                    {
                        placed.Add(candidate);
                        found = true;
                    }
                }

                if (!found)
                {
                    break;
                }
            }

            return placed;
        }

        private Vector3 Offset(Vector3 from, double distance)
        {
            double angle = random.NextDouble() * Math.PI * 2.0;
            return new Vector3((float)(from.X + Math.Cos(angle) * distance), 0f, (float)(from.Z + Math.Sin(angle) * distance));
        }

        private bool IsDepositValid(Vector3 position, int anchorElevation, List<Vector3> sameCluster, List<Vector3>? pending)
        {
            if (!terrain.TryWorldToCell(position, out int x, out int z))
            {
                return false;
            }

            int cell = terrain.Index(x, z);
            if (!terrain.IsWalkable(cell) || terrain.FlatDistanceMeters(cell) < rules.DepositCliffClearance
                || !IsReachableFromEveryHq(cell)
                || draft.CellElevation(cell) != anchorElevation
                || IsNearHq(position, rules.DepositHqClearance))
            {
                return false;
            }

            return !IsWithin(position, sameCluster, rules.DepositSpacingInCluster)
                && !IsWithin(position, deposits, rules.DepositSpacingBetweenClusters)
                && (pending == null || !IsWithin(position, pending, rules.DepositSpacingBetweenClusters));
        }

        private static bool IsWithin(Vector3 position, List<Vector3> others, float distance)
        {
            float sqr = distance * distance;
            foreach (Vector3 other in others)
            {
                if (position.DistanceSquaredTo(other) < sqr)
                {
                    return true;
                }
            }

            return false;
        }
    }
}
