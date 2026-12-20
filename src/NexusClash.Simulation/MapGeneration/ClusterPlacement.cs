using System;
using System.Collections.Generic;

using System.Numerics;
using NexusClash.Simulation.Buildings;

namespace NexusClash.Simulation.MapGeneration;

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
        private readonly MapDraft _draft;
        private readonly MapRandom _random;
        private readonly MapTerrain _terrain;
        private readonly IReadOnlyList<GroundDistanceField> _fields;
        private readonly IReadOnlyList<SideId> _sides;
        private readonly List<int> _candidates = new();
        private readonly List<int> _highGroundCandidates = new();
        private readonly List<Vector3> _centres = new();
        private readonly List<Vector3> _deposits = new();
        private readonly int _pairToleranceCost;
        private readonly int _baseElevation;
        private readonly double _spreadTarget;
        private readonly MapGenerationRules _rules;
        private readonly BuildGrid _grid;

        public Placement(MapDraft draft, MapRandom random)
        {
            this._draft = draft;
            this._random = random;
            _terrain = draft.Terrain;
            _rules = draft.Rules;
            _grid = new BuildGrid(_terrain.CellsX, _terrain.CellsZ, _terrain.Origin);
            _fields = draft.HqFields;
            _sides = draft.Sides;
            float toleranceMeters = SimMath.Min(_rules.ClusterPairTolerance, SimMath.Max(1f, _rules.NearestGoodTolerance));
            _pairToleranceCost = (int)(toleranceMeters * GroundDistanceField.StraightCost);
            _spreadTarget = _rules.ClusterSpreadMinTarget + (1.0 - _rules.ClusterSpreadMinTarget) * draft.Settings.ClusterSpread;

            float edgeCost = draft.Rules.ClusterEdgeInset * GroundDistanceField.StraightCost;
            int minElevation = int.MaxValue;
            int maxElevation = int.MinValue;
            for (int i = 0; i < _terrain.CellCount; i++)
            {
                if (!_terrain.IsWalkable(i) || _terrain.EdgeDistanceCost(i) < edgeCost
                    || _terrain.FlatDistanceMeters(i) < _rules.DepositCliffClearance
                    || !IsReachableFromEveryHq(i)
                    || IsNearHq(_terrain.CellCenter(i), draft.Rules.ClusterHqClearance))
                {
                    continue;
                }

                _candidates.Add(i);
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

            if (_candidates.Count > 0 && maxElevation > minElevation)
            {
                _baseElevation = minElevation;
                foreach (int cell in _candidates)
                {
                    if (draft.CellElevation(cell) > _baseElevation)
                    {
                        _highGroundCandidates.Add(cell);
                    }
                }
            }
        }

        public bool HasHighGround => _highGroundCandidates.Count > 0;

        public bool EveryClusterHasStationRoom()
        {
            foreach (GeneratedCluster cluster in _draft.Clusters)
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
            List<Vector3> all = new(_deposits);
            all.AddRange(cluster);
            if (pending != null)
            {
                all.AddRange(pending);
            }

            return StationRoom.Exists(_terrain, _rules, cluster, all, IsReachableFromEveryHq);
        }

        private bool IsReachableFromEveryHq(int cell)
        {
            foreach (GroundDistanceField field in _fields)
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
            _centres.Add(_terrain.CellCenter(centreCell));
            _deposits.AddRange(cluster.Deposits);

            // Spacing above works on the base plane; the Map's Deposits stand on the ground.
            List<Vector3> grounded = new(cluster.Deposits.Count);
            foreach (Vector3 deposit in cluster.Deposits)
            {
                grounded.Add(_terrain.OnGround(deposit));
            }

            _draft.AddCluster(cluster with { Deposits = grounded });
        }

        private int RollDepositCount(RawResourceType type)
        {
            DepositCountRange range = _draft.Rules.DepositsFor(type);
            return _random.Next(SimMath.Max(1, range.Min), SimMath.Max(range.Min, range.Max) + 1);
        }

        private List<int> Spaced(List<int> cells)
        {
            List<int> spaced = new(cells.Count);
            foreach (int cell in cells)
            {
                if (IsSpaced(_terrain.CellCenter(cell)))
                {
                    spaced.Add(cell);
                }
            }

            return spaced;
        }

        private bool IsSpaced(Vector3 centre)
        {
            float minSqr = _draft.Rules.ClusterSpacing * _draft.Rules.ClusterSpacing;
            foreach (Vector3 other in _centres)
            {
                if (SimMath.DistanceSquared(centre, other) < minSqr)
                {
                    return false;
                }
            }

            return true;
        }

        private bool IsNearHq(Vector3 position, float distance)
        {
            float sqr = distance * distance;
            foreach (SideId side in _sides)
            {
                Vector3 hq = _draft.HqPosition(side);
                hq.Y = position.Y;
                if (SimMath.DistanceSquared(position, hq) < sqr)
                {
                    return true;
                }
            }

            return false;
        }

        private List<Vector3> Scatter(RawResourceType type, int anchorCell, int count, List<Vector3>? pending)
        {
            Vector3 anchor = _terrain.CellCenter(anchorCell);
            int anchorElevation = _draft.CellElevation(anchorCell);
            float radius = _rules.ClusterRadiusFor(type);
            List<Vector3> placed = new(count);
            for (int slot = 0; slot < count; slot++)
            {
                bool found = false;
                for (int attempt = 0; attempt < MaxDepositAttemptsPerSlot && !found; attempt++)
                {
                    Vector3 candidate = slot == 0
                        ? Offset(anchor, attempt == 0 ? 0.0 : SimMath.Sqrt(_random.NextDouble()) * SimMath.Min(1.5, radius * 0.35))
                        : Offset(placed[_random.Next(0, placed.Count)], _random.Range(_rules.DepositStepMin, _rules.DepositStepMax));
                    if (slot > 0 && SimMath.DistanceSquared(candidate, anchor) > radius * radius)
                    {
                        candidate = Offset(anchor, SimMath.Sqrt(_random.NextDouble()) * radius);
                    }

                    // Deposits stand on the Build grid (ADR 0014): their footprint covers whole cells,
                    // so an even footprint's centre sits on a cell corner.
                    candidate = _grid.SnapFootprint(candidate, _rules.DepositFootprint);

                    // Snapping can carry a candidate just past the cluster's spread.
                    if (slot > 0 && SimMath.DistanceSquared(candidate, anchor) > radius * radius)
                    {
                        continue;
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
            double angle = _random.NextDouble() * SimMath.Pi * 2.0;
            return new Vector3((float)(from.X + SimMath.Cos(angle) * distance), 0f, (float)(from.Z + SimMath.Sin(angle) * distance));
        }

        private bool IsDepositValid(Vector3 position, int anchorElevation, List<Vector3> sameCluster, List<Vector3>? pending)
        {
            if (IsNearHq(position, _rules.DepositHqClearance) || !CoversOpenGround(position, anchorElevation))
            {
                return false;
            }

            return !IsWithin(position, sameCluster, _rules.DepositSpacingInCluster)
                && !IsWithin(position, _deposits, _rules.DepositSpacingBetweenClusters)
                && (pending == null || !IsWithin(position, pending, _rules.DepositSpacingBetweenClusters));
        }

        /// <summary>True when every cell under a Deposit at <paramref name="position"/> is open, flat, reachable ground on <paramref name="elevation"/>.</summary>
        private bool CoversOpenGround(Vector3 position, int elevation)
        {
            // Nudged half a cell in from the footprint's edges, so each sample lands inside a covered cell.
            Vector2 half = _rules.DepositFootprint * 0.5f;
            if (!_terrain.TryWorldToCell(new Vector3(position.X - half.X + MapTerrain.CellSize * 0.5f, 0f, position.Z - half.Y + MapTerrain.CellSize * 0.5f), out int minX, out int minZ)
                || !_terrain.TryWorldToCell(new Vector3(position.X + half.X - MapTerrain.CellSize * 0.5f, 0f, position.Z + half.Y - MapTerrain.CellSize * 0.5f), out int maxX, out int maxZ))
            {
                return false;
            }

            for (int z = minZ; z <= maxZ; z++)
            {
                for (int x = minX; x <= maxX; x++)
                {
                    int cell = _terrain.Index(x, z);
                    if (!_terrain.IsWalkable(cell) || _terrain.FlatDistanceMeters(cell) < _rules.DepositCliffClearance
                        || !IsReachableFromEveryHq(cell)
                        || _draft.CellElevation(cell) != elevation)
                    {
                        return false;
                    }
                }
            }

            return true;
        }

        private static bool IsWithin(Vector3 position, List<Vector3> others, float distance)
        {
            float sqr = distance * distance;
            foreach (Vector3 other in others)
            {
                if (SimMath.DistanceSquared(position, other) < sqr)
                {
                    return true;
                }
            }

            return false;
        }
    }
}
