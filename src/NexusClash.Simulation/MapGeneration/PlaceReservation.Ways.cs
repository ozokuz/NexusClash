using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;

namespace NexusClash.Simulation.MapGeneration;

/// <summary>How far everybody has to a spot, and how fair that makes it.</summary>
internal static partial class PlaceReservation
{
    /// <summary>The ways by ground from every HQ, in tenths of a metre.</summary>
    private sealed class Ways
    {
        private static readonly System.Collections.Immutable.ImmutableArray<Vector3> _here = [Vector3.Zero];
        private static readonly System.Collections.Immutable.ImmutableArray<Vector3> _sideways = [Vector3.UnitX, -Vector3.UnitX, Vector3.UnitZ, -Vector3.UnitZ];

        private readonly MapDraft _draft;
        private readonly IReadOnlyList<GroundDistanceField> _fields;
        private readonly SideId[][] _teams;

        public Ways(MapDraft draft, IReadOnlyList<GroundDistanceField> fields)
        {
            _draft = draft;
            _fields = fields;
            _teams = [.. draft.Sides.GroupBy(side => MatchFormats.TeamOf(draft.Rules.Format, side)).Select(team => team.ToArray())];
            BetweenRivals = int.MaxValue;
            foreach (SideId side in draft.Sides)
            {
                foreach (SideId rival in MatchFormats.EnemiesOf(draft.Rules.Format, side))
                {
                    BetweenRivals = SimMath.Min(BetweenRivals, Between(side, rival));
                }
            }
        }

        /// <summary>The shortest way between the HQs of two Teams. It is measured without what stands on the Map, as an HQ is in its own way.</summary>
        public int BetweenRivals { get; }

        public List<Candidate> Judge(List<Vector3> spots, SideId[] slot, PlaceSetRules rules, int least, int most)
        {
            List<Candidate> judged = [];
            foreach (Vector3 spot in spots)
            {
                if (Judge(spot, slot, rules.IsClosed ? rules.Cells * MapTerrain.CellSize : 0f) is Candidate each && each.Way >= least && each.Way <= most && each.Unfair <= rules.UnfairPerMille
                    && (long)each.Way * _draft.Rules.NearerPerMille <= (long)each.Others * PerMille)
                {
                    judged.Add(each);
                }
            }

            return judged;
        }

        /// <summary>By how much the ways of one set are unlike each other, in thousandths; more than any rule allows when somebody has no way to a place, or one lies nearer to somebody it isn't for.</summary>
        public int UnfairnessOf(IEnumerable<ReservedPlace> set)
        {
            List<Candidate> judged = [];
            foreach (ReservedPlace place in set)
            {
                if (Judge(place.Position, [.. place.For], place.WayRound > 0f ? place.Size.X : 0f) is not Candidate each || each.Others <= each.Way)
                {
                    return PerMille;
                }

                judged.Add(each);
            }

            return Unlike(judged, set.First().WayRound > 0f);
        }

        /// <summary>Each two Teams that have no third between them, as all their Sides; none with two Teams, or when that would give one Team more neighbours than another.</summary>
        public List<SideId[]> Neighbours()
        {
            SideId[][] teams = _teams;
            if (teams.Length < 3)
            {
                return [];
            }

            List<SideId[]> pairs = [];
            int[] counts = new int[teams.Length];
            for (int a = 0; a < teams.Length; a++)
            {
                for (int b = a + 1; b < teams.Length; b++)
                {
                    long way = Between(teams[a], teams[b]);
                    if (!teams.Where((_, c) => c != a && c != b).Any(third => SimMath.Max(Between(teams[a], third), Between(teams[b], third)) < way * _draft.Rules.NeighbourPerMille / PerMille))
                    {
                        pairs.Add([.. teams[a], .. teams[b]]);
                        counts[a]++;
                        counts[b]++;
                    }
                }
            }

            return counts.Distinct().Count() == 1 ? pairs : [];
        }

        /// <summary>How far everybody has to <paramref name="spot"/>, or to the nearest side of what is closed and <paramref name="solid"/> metres wide there; null when somebody has no way.</summary>
        private Candidate? Judge(Vector3 spot, SideId[] slot, float solid)
        {
            // It is asked for thousands of spots, so nothing is allocated here.
            Span<int> cells = stackalloc int[_sideways.Length];
            int count = 0;
            float reach = solid > 0f ? (solid + MapTerrain.CellSize) * 0.5f : 0f;
            foreach (Vector3 away in solid > 0f ? _sideways : _here)
            {
                if (_draft.Terrain.TryWorldToCell(spot + (away * reach), out int x, out int z))
                {
                    cells[count++] = _draft.Terrain.Index(x, z);
                }
            }

            if (count == 0)
            {
                return null;
            }

            int shortest = int.MaxValue;
            int longest = 0;
            int others = int.MaxValue;
            foreach (SideId[] team in _teams)
            {
                // Of partners the nearer one counts, but in a place for one Side only its own way does.
                bool isConcerned = IsAnyOf(team, slot);
                int way = GroundDistanceField.Unreachable;
                foreach (SideId side in team)
                {
                    for (int i = 0; i < count && (!isConcerned || Array.IndexOf(slot, side) >= 0); i++)
                    {
                        way = SimMath.Min(way, _fields[(int)side].CostAt(cells[i]));
                    }
                }

                if (way == GroundDistanceField.Unreachable)
                {
                    return null;
                }

                if (isConcerned)
                {
                    shortest = SimMath.Min(shortest, way);
                    longest = SimMath.Max(longest, way);
                }
                else
                {
                    others = SimMath.Min(others, way);
                }
            }

            return new Candidate(spot, longest, Unlike(shortest, longest), others == int.MaxValue ? int.MaxValue / 2 : others);
        }

        private static bool IsAnyOf(SideId[] team, SideId[] slot)
        {
            foreach (SideId side in team)
            {
                if (Array.IndexOf(slot, side) >= 0)
                {
                    return true;
                }
            }

            return false;
        }

        private int Between(SideId[] team, SideId[] other) => team.Min(side => other.Min(rival => Between(side, rival)));

        private int Between(SideId side, SideId rival) => _draft.HqFields[(int)side].CostAt(_draft.HqCell(rival));
    }
}
