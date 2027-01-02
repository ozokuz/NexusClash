using System;
using System.Collections.Generic;
using System.Linq;

using System.Numerics;
using NexusClash.Simulation.Definitions;

namespace NexusClash.Simulation.MapGeneration;

/// <summary>
/// The Cluster sets of <see cref="ClusterPlacement"/>: each Side's Starter Clusters, contested
/// Clusters placed one per Side at matching ground distances, and the leftover Clusters in the middle.
/// </summary>
public static partial class ClusterPlacement
{
    /// <summary>Placing Starter, contested and middle Clusters for every Side.</summary>
    private sealed partial class Placement
    {
        /// <summary>
        /// True when <paramref name="cell"/> is within Starter reach of <paramref name="side"/>'s HQ and
        /// clearly nearer to it than to any other HQ.
        /// </summary>
        private bool IsStarterSpotFor(int side, int cell, int minCost, int maxCost)
        {
            int own = _fields[side].CostAt(cell);
            if (own < minCost || own > maxCost)
            {
                return false;
            }

            for (int other = 0; other < _fields.Count; other++)
            {
                if (other != side && (long)own * 3 >= (long)_fields[other].CostAt(cell) * 2)
                {
                    return false;
                }
            }

            return true;
        }

        /// <summary>
        /// Each Side's ground cost to its nearest Cluster of <paramref name="good"/> already placed, or
        /// <see cref="int.MaxValue"/> with none.
        /// </summary>
        private int[] NearestCosts(DefinitionId good)
        {
            int[] nearest = new int[_fields.Count];
            Array.Fill(nearest, int.MaxValue);
            foreach (GeneratedCluster cluster in _draft.Clusters)
            {
                if (cluster.Good != good)
                {
                    continue;
                }

                foreach (Vector3 deposit in cluster.Deposits)
                {
                    if (!_terrain.TryWorldToCell(deposit, out int x, out int z))
                    {
                        continue;
                    }

                    for (int side = 0; side < nearest.Length; side++)
                    {
                        nearest[side] = SimMath.Min(nearest[side], _fields[side].CostAt(_terrain.Index(x, z)));
                    }
                }
            }

            return nearest;
        }

        /// <summary>
        /// True when <paramref name="cell"/> is nearer some HQ than that Side's nearest Cluster so far
        /// (<see cref="NearestCosts"/>), so a Cluster there would be that Side's nearest.
        /// </summary>
        private bool IsNearerThanNearest(int[] nearestCosts, int cell)
        {
            for (int side = 0; side < nearestCosts.Length; side++)
            {
                if (nearestCosts[side] != int.MaxValue && _fields[side].CostAt(cell) < nearestCosts[side])
                {
                    return true;
                }
            }

            return false;
        }

        /// <summary>
        /// How far <paramref name="cell"/> is from matching, for <paramref name="side"/>, the first
        /// Cluster of a contested set: its own HQ's cost and the nearest other HQ's cost. Three or
        /// four HQs rarely stand evenly enough for both to match, so there the Cluster may stand
        /// further from the other HQs than the first did, just not nearer: it then can't be another
        /// Side's nearest goods.
        /// </summary>
        private int ContestedMismatch(int side, int cell, int toOwn, int toOther)
        {
            int own = SimMath.Abs(_fields[side].CostAt(cell) - toOwn);
            int other = NearestOtherCost(side, cell) - toOther;
            return own + (_fields.Count == 2 ? SimMath.Abs(other) : SimMath.Max(0, -other));
        }

        /// <summary>The ground cost from <paramref name="cell"/> to the nearest HQ other than <paramref name="side"/>'s.</summary>
        private int NearestOtherCost(int side, int cell)
        {
            int nearest = int.MaxValue;
            for (int other = 0; other < _fields.Count; other++)
            {
                if (other != side)
                {
                    nearest = SimMath.Min(nearest, _fields[other].CostAt(cell));
                }
            }

            return nearest;
        }

        /// <summary><see cref="TryPlaceStarterSet"/>, on ground that never burns.</summary>
        public bool TryPlaceStarters(RawResourceRules resource)
        {
            _isStarter = true;
            bool isPlaced = TryPlaceStarterSet(resource);
            _isStarter = false;
            return isPlaced;
        }

        /// <summary>
        /// Places one Starter Cluster of <paramref name="resource"/> for every Side, each about as far by
        /// ground from its own HQ as the first Side's.
        /// </summary>
        private bool TryPlaceStarterSet(RawResourceRules resource)
        {
            int minCost = (int)(_draft.Rules.StarterClusterMinDistance * GroundDistanceField.StraightCost);
            int maxCost = (int)(_draft.Rules.StarterClusterMaxDistance * GroundDistanceField.StraightCost);
            List<int> firstOptions = new();
            List<int> candidates = For(resource, _candidates);
            foreach (int cell in candidates)
            {
                if (IsStarterSpotFor(0, cell, minCost, maxCost))
                {
                    firstOptions.Add(cell);
                }
            }

            firstOptions = Spaced(firstOptions);
            for (int attempt = 0; attempt < MaxPairAttempts && firstOptions.Count > 0; attempt++)
            {
                List<int> set = new() { _random.Pick(firstOptions) };
                int target = _fields[0].CostAt(set[0]);
                for (int side = 1; side < _fields.Count; side++)
                {
                    int owner = side;
                    int next = BestMatch(candidates, cell => IsStarterSpotFor(owner, cell, minCost, maxCost)
                        ? SimMath.Abs(_fields[owner].CostAt(cell) - target)
                        : int.MaxValue, set);
                    if (next < 0)
                    {
                        break;
                    }

                    set.Add(next);
                }

                if (set.Count == _fields.Count && TryAddSet(resource, ClusterRole.Starter, set))
                {
                    return true;
                }
            }

            return false;
        }

        public bool TryPlaceRemaining(RawResourceRules resource, int count, bool preferHighGround)
        {
            for (int placed = 0; placed + _fields.Count <= count; placed += _fields.Count)
            {
                if (!TryPlaceContestedSet(resource, preferHighGround))
                {
                    return false;
                }
            }

            for (int single = 0; single < count % _fields.Count; single++)
            {
                if (!TryPlaceContestedSingle(resource, preferHighGround))
                {
                    return false;
                }
            }

            return true;
        }

        /// <summary><see cref="TryPlaceRemaining"/> for Clusters that only a Storm lays dry.</summary>
        public bool TryPlaceDeep(RawResourceRules resource, int count)
        {
            _isDeep = true;
            bool isPlaced = TryPlaceRemaining(resource, count, preferHighGround: false);
            _isDeep = false;
            return isPlaced;
        }

        private bool TryPlaceContestedSet(RawResourceRules resource, bool preferHighGround)
        {
            if (preferHighGround)
            {
                if (TryPlaceContestedSetFrom(resource, _highGroundCandidates, _highGroundCandidates))
                {
                    return true;
                }

                if (TryPlaceContestedSetFrom(resource, _highGroundCandidates, _candidates))
                {
                    return true;
                }
            }

            List<int> candidates = For(resource, _candidates);
            return TryPlaceContestedSetFrom(resource, candidates, candidates);
        }

        /// <summary>
        /// Places one contested Cluster per Side: a template Side's drawn by Cluster Spread, and each
        /// other Side's as far from its own HQ and from the nearest other HQ. With two HQs the
        /// template is always the first Side's. With three or four the template Cluster stands
        /// nearest its own HQ, so every Cluster of the set is nearest its own Side's HQ and is each
        /// Side's nearest of the set; the template Side takes turns between tries, because HQs
        /// crowded together can't match a Cluster deep in a lone HQ's ground.
        /// </summary>
        private bool TryPlaceContestedSetFrom(RawResourceRules resource, List<int> firstPool, List<int> secondPool)
        {
            int count = _fields.Count;
            var options = new List<int>?[count];
            double[][] weights = new double[count][];
            double[] totals = new double[count];
            for (int attempt = 0; attempt < MaxPairAttempts; attempt++)
            {
                int template = count == 2 ? 0 : attempt % count;
                if (options[template] == null)
                {
                    options[template] = Spaced(count == 2 ? firstPool : firstPool.FindAll(cell => _fields[template].CostAt(cell) <= NearestOtherCost(template, cell)));
                    weights[template] = ComputeSpreadWeights(options[template]!, out totals[template]);
                }

                List<int> templateOptions = options[template]!;
                if (templateOptions.Count == 0)
                {
                    if (count == 2)
                    {
                        return false;
                    }

                    continue;
                }

                int[] set = new int[count];
                set[template] = PickWeighted(templateOptions, weights[template], totals[template]);
                List<int> partners = new() { set[template] };
                int toOwn = _fields[template].CostAt(set[template]);
                int toOther = NearestOtherCost(template, set[template]);
                for (int side = 0; side < count && partners.Count > 0; side++)
                {
                    if (side == template)
                    {
                        continue;
                    }

                    int owner = side;
                    int next = BestMatch(secondPool, cell => ContestedMismatch(owner, cell, toOwn, toOther), partners);
                    if (next < 0)
                    {
                        partners.Clear();
                    }
                    else
                    {
                        set[side] = next;
                        partners.Add(next);
                    }
                }

                if (partners.Count == count && TryAddSet(resource, ClusterRole.Contested, [.. set]))
                {
                    return true;
                }
            }

            return false;
        }

        /// <summary>Places all that the settings ask for of <paramref name="resource"/> as one Cluster, as near the middle as there is ground about as far from every HQ. It holds as many of the Deposits as fit there.</summary>
        public bool TryPlaceVein(RawResourceRules resource)
        {
            int clusters = _draft.Settings.ClustersOf(resource.Good) * (resource.IsDoubled ? 2 : 1);
            return clusters == 0 || TryPlaceContestedSingleFrom(
                resource with
                {
                    Deposits = new DepositCountRange(SimMath.Max(1, resource.Deposits.Min) * clusters, resource.Deposits.Max * clusters),
                    ClusterRadius = resource.ClusterRadius * SimMath.Min(MostVeinRadius, (float)SimMath.Sqrt(clusters)),
                },
                For(resource, _candidates),
                isVein: true);
        }

        private bool TryPlaceContestedSingle(RawResourceRules resource, bool preferHighGround)
        {
            if (preferHighGround && TryPlaceContestedSingleFrom(resource, _highGroundCandidates))
            {
                return true;
            }

            return TryPlaceContestedSingleFrom(resource, For(resource, _candidates));
        }

        /// <summary>
        /// Places one Cluster in the middle, where the ground distances to every HQ spread least.
        /// Two HQs always have a line of cells as far from both, so the spread must stay within the
        /// pair tolerance; three or four HQs have at most a point, so the Cluster goes within the
        /// pair tolerance of the least spread a spaced cell still has, and never nearer a Side than
        /// that Side's nearest Cluster of the Raw resource.
        /// </summary>
        private bool TryPlaceContestedSingleFrom(RawResourceRules resource, List<int> pool, bool isVein = false)
        {
            List<int> spaced = Spaced(pool);
            if (_fields.Count > 2)
            {
                int[] nearestCosts = NearestCosts(resource.Good);
                spaced = spaced.FindAll(cell => !IsNearerThanNearest(nearestCosts, cell));
            }

            int[] spreads = new int[spaced.Count];
            int leastSpread = int.MaxValue;
            for (int i = 0; i < spaced.Count; i++)
            {
                int nearest = int.MaxValue;
                int furthest = 0;
                foreach (GroundDistanceField field in _fields)
                {
                    nearest = SimMath.Min(nearest, field.CostAt(spaced[i]));
                    furthest = SimMath.Max(furthest, field.CostAt(spaced[i]));
                }

                spreads[i] = furthest - nearest;
                leastSpread = SimMath.Min(leastSpread, spreads[i]);
            }

            int threshold = _fields.Count == 2 ? _pairToleranceCost : leastSpread + _pairToleranceCost;
            List<int> middle = new();
            for (int i = 0; i < spaced.Count; i++)
            {
                if (spreads[i] <= threshold)
                {
                    middle.Add(spaced[i]);
                }
            }

            if (isVein && middle.Count > 0)
            {
                int closest = middle.Min(FurthestCost);
                middle = middle.FindAll(cell => FurthestCost(cell) <= closest + _pairToleranceCost);
            }

            // A vein is wide, so which of its Deposits lie nearest to each HQ counts as well: the most even of all the tries stays.
            (List<Vector3> Deposits, int Cell, int Spread)? best = null;
            for (int attempt = 0; attempt < MaxPairAttempts && middle.Count > 0; attempt++)
            {
                int cell = _random.Pick(middle);
                List<Vector3> positions = Scatter(resource, cell, RollDepositCount(resource), null);
                if (positions.Count == 0 || !HasStationRoom(positions, null))
                {
                    continue;
                }

                int spread = isVein ? SpreadOf(positions) : 0;
                if (best == null || spread < best.Value.Spread)
                {
                    best = (positions, cell, spread);
                }

                if (spread <= _pairToleranceCost / 2)
                {
                    break;
                }
            }

            if (best is not (List<Vector3> deposits, int middleCell, _))
            {
                return false;
            }

            Commit(new GeneratedCluster(resource.Good, ClusterRole.Contested, null, deposits), middleCell);
            return true;
        }

        /// <summary>How much further the nearest of <paramref name="deposits"/> is from one HQ than from another, in ground cost.</summary>
        private int SpreadOf(List<Vector3> deposits)
        {
            int[] nearest = [.. _fields.Select(field => deposits.Min(deposit => _terrain.TryWorldToCell(deposit, out int x, out int z) ? field.CostAt(_terrain.Index(x, z)) : int.MaxValue))];
            return nearest.Max() - nearest.Min();
        }

        /// <summary>The ground cost from <paramref name="cell"/> to the HQ that is furthest from it.</summary>
        private int FurthestCost(int cell) => _fields.Max(field => field.CostAt(cell));

        private double[] ComputeSpreadWeights(List<int> options, out double totalWeight)
        {
            double[] weights = new double[options.Count];
            double invTwoSigmaSq = 1.0 / (2.0 * _rules.ClusterSpreadBandWidth * _rules.ClusterSpreadBandWidth);
            totalWeight = 0.0;
            for (int i = 0; i < options.Count; i++)
            {
                int cell = options[i];
                // 1 where every HQ is as far, falling toward 0 next to one HQ.
                int nearest = int.MaxValue;
                long total = 0;
                foreach (GroundDistanceField field in _fields)
                {
                    nearest = SimMath.Min(nearest, field.CostAt(cell));
                    total += field.CostAt(cell);
                }

                double middleFactor = (double)_fields.Count * nearest / SimMath.Max(1L, total);
                double diff = middleFactor - _spreadTarget;
                double weight = SimMath.Exp(-(diff * diff) * invTwoSigmaSq) + MinCandidateWeight;
                weights[i] = weight;
                totalWeight += weight;
            }

            return weights;
        }

        private int PickWeighted(List<int> options, double[] weights, double totalWeight)
        {
            double pick = _random.NextDouble() * totalWeight;
            double cumulative = 0.0;
            for (int i = 0; i < options.Count; i++)
            {
                cumulative += weights[i];
                if (pick <= cumulative)
                {
                    return options[i];
                }
            }

            return options[^1];
        }

        /// <summary>
        /// The spaced candidate in <paramref name="pool"/>, clear of the <paramref name="partners"/>,
        /// scoring lowest under <paramref name="score"/>, within tolerance; -1 if none.
        /// </summary>
        private int BestMatch(List<int> pool, Func<int, int> score, List<int> partners)
        {
            int best = -1;
            int bestScore = _pairToleranceCost + 1;
            float minPartnerSqr = _draft.Rules.ClusterSpacing * _draft.Rules.ClusterSpacing;
            foreach (int cell in pool)
            {
                int s = score(cell);
                if (s >= bestScore)
                {
                    continue;
                }

                Vector3 centre = _terrain.CellCenter(cell);
                if (IsNearPartner(centre, partners, minPartnerSqr) || !IsSpaced(centre))
                {
                    continue;
                }

                best = cell;
                bestScore = s;
            }

            return best;
        }

        private bool IsNearPartner(Vector3 centre, List<int> partners, float minSqr)
        {
            foreach (int partner in partners)
            {
                if (SimMath.DistanceSquared(centre, _terrain.CellCenter(partner)) < minSqr)
                {
                    return true;
                }
            }

            return false;
        }

        /// <summary>Scatters one Cluster per cell, all with as many Deposits, and commits them if each has Station room.</summary>
        private bool TryAddSet(RawResourceRules resource, ClusterRole role, List<int> cells)
        {
            int count = RollDepositCount(resource);
            List<List<Vector3>> scattered = new(cells.Count);
            List<Vector3> pending = new();
            foreach (int cell in cells)
            {
                List<Vector3> positions = Scatter(resource, cell, count, pending.Count == 0 ? null : pending);
                scattered.Add(positions);
                pending.AddRange(positions);
            }

            int equal = int.MaxValue;
            foreach (List<Vector3> positions in scattered)
            {
                equal = SimMath.Min(equal, positions.Count);
            }

            if (equal == 0)
            {
                return false;
            }

            foreach (List<Vector3> positions in scattered)
            {
                positions.RemoveRange(equal, positions.Count - equal);
            }

            for (int i = 0; i < scattered.Count; i++)
            {
                List<Vector3> others = new();
                for (int j = 0; j < scattered.Count; j++)
                {
                    if (j != i)
                    {
                        others.AddRange(scattered[j]);
                    }
                }

                if (!HasStationRoom(scattered[i], others))
                {
                    return false;
                }
            }

            for (int i = 0; i < cells.Count; i++)
            {
                Commit(new GeneratedCluster(resource.Good, role, role == ClusterRole.Starter ? _sides[i] : null, scattered[i]), cells[i]);
            }

            return true;
        }
    }
}
