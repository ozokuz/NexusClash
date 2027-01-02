using System;
using System.Collections.Generic;
using System.Linq;

using System.Numerics;
using NexusClash.Simulation.Buildings;

namespace NexusClash.Simulation.MapGeneration;

/// <summary>
/// Rule-based Cluster stage (#104). Places the Clusters of every Raw resource in
/// <see cref="MapGenerationRules.RawResources"/>, in that order: first each Side's guaranteed Starter
/// Clusters within easy reach of its HQ, then the remaining Clusters biased by
/// <see cref="MapSettings.ClusterSpread"/> (0 toward the HQs, 1 toward the contested middle), those of
/// Raw resources without Starter Clusters first. The order of the draws is part of what a Map seed means.
/// Clusters go in sets of one per Side at matching ground distances, so every Side gets the same
/// share; a remainder that doesn't fill a set goes in the middle, about as far from every HQ. When
/// <see cref="MapSettings.PreferHighGround"/> is set and the terrain has raised Elevation levels
/// (<see cref="MapDraft.CellElevation"/>), the Clusters of Raw resources that prefer High ground go
/// there first and fall back to lower ground only when no High-ground spot fits. Deposits keep clear of Cliffs and
/// Ramps (<see cref="MapTerrain.FlatDistanceMeters"/>), each Cluster's Deposits share one
/// Elevation level, and every Cluster leaves room for its Resource Station on that level
/// (<see cref="StationRoom"/>, #114), or over each Deposit when buildings stand on them. Deposits sit on the ground. Every random draw comes from
/// <see cref="MapRandom"/>, and requested counts that cannot fit fail cleanly, but where ground closes by a clock (<see cref="TimedLandRecord"/>): such a Map has as many as fit.
/// </summary>
public static partial class ClusterPlacement
{
    // Search effort and a numerical floor, not tuning: how many tries a pair or a Deposit gets
    // before this attempt gives up (the retry budget then re-rolls the Map).
    private const int MaxPairAttempts = 48;

    /// <summary>How many times as wide as one Cluster a vein may be (<see cref="RawResourceRules.IsOneVein"/>), so that the other Raw resources keep room.</summary>
    private const float MostVeinRadius = 2f;
    private const int MaxDepositAttemptsPerSlot = 32;
    private const double MinCandidateWeight = 1e-6;

    public static bool TryPlace(MapDraft draft, MapRandom random, out MapFailure failure)
    {
        MapSettings settings = draft.Settings;
        int starters = settings.StarterClustersPerSide;
        Placement placement = new(draft, random);
        foreach (RawResourceRules resource in draft.Rules.RawResources)
        {
            for (int i = 0; resource.FormsStarterClusters && i < starters; i++)
            {
                if (!placement.TryPlaceStarters(resource))
                {
                    return Fail(new RawResourceFailure(RawResourceFailureKind.NoRoomForStarterClusters, resource.Good), out failure);
                }
            }
        }

        // The Raw resources no Side is guaranteed go first, while there is still room to choose from.
        RawResourceRules[] inTurn = [.. draft.Rules.RawResources.Where(r => !r.FormsStarterClusters), .. draft.Rules.RawResources.Where(r => r.FormsStarterClusters)];
        if (!(draft.Rules.TimedLand == null ? TryPlaceAll(draft, placement, inTurn, out failure) : TryPlaceInTurns(draft, placement, inTurn, out failure)))
        {
            return false;
        }

        PlaceSecondOnes(draft, placement, inTurn);

        // A later Cluster's Deposits can take the room an earlier Cluster left for its Station.
        if (!placement.EveryClusterHasStationRoom())
        {
            return Fail("A Cluster has no room for its Resource Station.", out failure);
        }

        failure = MapFailure.None;
        return true;
    }

    private static bool TryPlaceAll(MapDraft draft, Placement placement, RawResourceRules[] inTurn, out MapFailure failure)
    {
        foreach (RawResourceRules resource in inTurn.Where(resource => resource.IsOneVein))
        {
            if (!placement.TryPlaceVein(resource))
            {
                return Fail(new RawResourceFailure(RawResourceFailureKind.NoRoomForClusters, resource.Good), out failure);
            }
        }

        foreach (RawResourceRules resource in inTurn)
        {
            if (!placement.TryPlaceRemaining(resource, ContestedOf(draft, resource), PrefersHighGround(draft, placement, resource)))
            {
                return Fail(new RawResourceFailure(RawResourceFailureKind.NoRoomForClusters, resource.Good), out failure);
            }
        }

        failure = MapFailure.None;
        return true;
    }

    /// <summary>
    /// The same where ground closes. There is little room of each kind, so each Raw resource first gets one Cluster for every Side, which it has to have, and only then as many more as fit, in turns. Before them one set of the places that come last takes its ground, or there would be none left. Clusters go in sets, so it is always as many for each Side.
    /// </summary>
    private static bool TryPlaceInTurns(MapDraft draft, Placement placement, RawResourceRules[] inTurn, out MapFailure failure)
    {
        int sides = draft.HqCells.Count;
        int[] deep = [.. inTurn.Select(resource => draft.Rules.TimedLand is { Land.DeepMark: > 0 } ? SimMath.Min(ContestedOf(draft, resource), resource.DeepClusters) : 0)];
        int[] left = [.. inTurn.Select((resource, i) => ContestedOf(draft, resource) - deep[i])];
        PlaceReservation.PlaceLast(draft, most: 1);
        for (bool isFirst = true; left.Any(count => count > 0); isFirst = false)
        {
            for (int i = 0; i < inTurn.Length; i++)
            {
                int count = SimMath.Min(left[i], sides);
                bool isPlaced = placement.TryPlaceRemaining(inTurn[i], count, PrefersHighGround(draft, placement, inTurn[i]));
                if (!isPlaced && isFirst && !inTurn[i].FormsStarterClusters)
                {
                    return Fail(new RawResourceFailure(RawResourceFailureKind.NoRoomForClusters, inTurn[i].Good), out failure);
                }

                left[i] = isPlaced ? left[i] - count : 0;
            }

            for (int i = 0; isFirst && i < inTurn.Length; i++)
            {
                _ = placement.TryPlaceDeep(inTurn[i], deep[i]);
            }
        }

        failure = MapFailure.None;
        return true;
    }

    /// <summary>Doubles the Clusters of each Raw resource that <see cref="RawResourceRules.IsDoubled"/> says it of, one set for every Side at a time and in turns, until nothing more fits. A Map without room for all of them is as good.</summary>
    private static void PlaceSecondOnes(MapDraft draft, Placement placement, RawResourceRules[] inTurn)
    {
        int sides = draft.HqCells.Count;
        int[] left = [.. inTurn.Select(resource => resource.IsDoubled && !resource.IsOneVein ? draft.Settings.ClustersOf(resource.Good) / sides : 0)];
        while (left.Any(sets => sets > 0))
        {
            for (int i = 0; i < inTurn.Length; i++)
            {
                left[i] = left[i] > 0 && placement.TryPlaceRemaining(inTurn[i], sides, PrefersHighGround(draft, placement, inTurn[i])) ? left[i] - 1 : 0;
            }
        }
    }

    /// <summary>How many Clusters of <paramref name="resource"/> the settings ask for besides the Starter Clusters.</summary>
    private static int ContestedOf(MapDraft draft, RawResourceRules resource) => resource.IsOneVein ? 0
        : draft.Settings.ClustersOf(resource.Good) - (resource.FormsStarterClusters ? draft.Settings.StarterClustersPerSide * draft.HqCells.Count : 0);

    private static bool PrefersHighGround(MapDraft draft, Placement placement, RawResourceRules resource) => draft.Settings.PreferHighGround && resource.PrefersHighGround && placement.HasHighGround;

    private static bool Fail(MapFailure reason, out MapFailure failure)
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

        /// <summary>True while Clusters are placed that only a Storm lays dry.</summary>
        private bool _isDeep;

        /// <summary>True while Starter Clusters are placed: those never lie in a channel, as the first lava would take them.</summary>
        private bool _isStarter;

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
                    || !IsReachableFromEveryHq(i) || _draft.IsReserved(_terrain.CellCenter(i), MapTerrain.CellSize, MapTerrain.CellSize)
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

        /// <summary>The <paramref name="cells"/> that Clusters of <paramref name="resource"/> may have their centre on: all of them, but on Maps with ground that closes.</summary>
        private List<int> For(RawResourceRules resource, List<int> cells) =>
            _rules.TimedLand == null || (resource.Ground == DepositGround.Any && !_isDeep && !_isStarter && _rules.TimedLand.Land.Islands == null) ? cells : cells.FindAll(cell => IsGroundFor(resource, cell));

        private bool IsGroundFor(RawResourceRules resource, int cell) => _rules.TimedLand is not TimedLandRules timed
            || (timed.Land.Islands is IslandsRecord islands ? (resource.Ground == DepositGround.Low ? islands.IsOuter(_terrain.MarkAt(cell)) : _terrain.MarkAt(cell) == 0)
                : (_isDeep ? DepositGround.Low : _isStarter && timed.Land.Channels != null ? DepositGround.Dry : resource.Ground) switch
                {
                    DepositGround.Low when timed.Land.Channels != null => _terrain.MarkAt(cell) != 0,
                    DepositGround.Low => _terrain.LevelAt(cell) == 0 && (!_isDeep || _terrain.FlatDistanceMeters(cell) >= timed.Land.DeepRadius),
                    DepositGround.Dry => !_terrain.IsClosed(cell, timed.ByClock) && _draft.DryWays?[cell] != true,
                    _ => true,
                });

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

            Vector2 half = _rules.StationFootprint * 0.5f;
            return StationRoom.Exists(_terrain, _rules, cluster, all, cell => IsReachableFromEveryHq(cell) && !TouchesBridge(cell, half) && !_draft.IsReserved(_terrain.CellCenter(cell), half.X, half.Y));
        }

        /// <summary>Whether a building in the middle of <paramref name="cell"/> would stand on a bridge, where nobody may build.</summary>
        private bool TouchesBridge(int cell, Vector2 half) =>
            _rules.TimedLand?.Land.Islands is IslandsRecord islands && _terrain.IsAreaClosed(_terrain.CellCenter(cell), half.X, half.Y, islands.Bridges);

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

            _draft.AddCluster(cluster with { Deposits = grounded, IsDeep = _isDeep });
        }

        private int RollDepositCount(RawResourceRules resource)
        {
            DepositCountRange range = resource.Deposits;
            if (_isDeep)
            {
                return SimMath.Max(1, range.Max);
            }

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

        private List<Vector3> Scatter(RawResourceRules resource, int anchorCell, int count, List<Vector3>? pending)
        {
            Vector3 anchor = _terrain.CellCenter(anchorCell);
            int anchorElevation = _draft.CellElevation(anchorCell);
            float radius = resource.ClusterRadius;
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

                    if (IsDepositValid(candidate, anchorElevation, placed, pending) && IsOnGroundFor(resource, candidate)
                        && (resource.SiteCells == 0 || StationRoom.FitsOver(_terrain, _rules, candidate, resource.SiteCells)))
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
            if (IsNearHq(position, _rules.DepositHqClearance) || !CoversOpenGround(position, anchorElevation) || IsReserved(position))
            {
                return false;
            }

            return !IsWithin(position, sameCluster, _rules.DepositSpacingInCluster)
                && !IsWithin(position, _deposits, _rules.DepositSpacingBetweenClusters)
                && (pending == null || !IsWithin(position, pending, _rules.DepositSpacingBetweenClusters));
        }

        private bool IsOnGroundFor(RawResourceRules resource, Vector3 position) =>
            _rules.TimedLand == null || (_terrain.TryWorldToCell(position, out int x, out int z) && IsGroundFor(resource, _terrain.Index(x, z)) && IsGroundFor(resource, _terrain.Index(x - 1, z - 1)));

        /// <summary>True when a Deposit at <paramref name="position"/> would stand on a place that is kept free, or shut the way past it.</summary>
        private bool IsReserved(Vector3 position) =>
            _draft.IsReserved(position, (_rules.DepositFootprint.X * 0.5f) + MapTerrain.CellSize, (_rules.DepositFootprint.Y * 0.5f) + MapTerrain.CellSize);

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
