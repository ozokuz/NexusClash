using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using NexusClash.Simulation.Definitions;

namespace NexusClash.Simulation.MapGeneration;

/// <summary>
/// Gives some pieces of a finished fill to other fills that stand among them in groups (<see cref="FillGroupRecord"/>), such as pines between snowdrifts. No piece moves, so all that the generator made sure of
/// stays true: what was closed is closed, and every way is open. It draws from a stream of its own, so a fill without groups is laid as it always was.
/// </summary>
internal static class FillGroups
{
    private const int Salt = 0x47726F76;
    private const int WaterSalt = 0x49636521;

    /// <summary>The mark of the pieces that make room for frozen water.</summary>
    private const byte Water = byte.MaxValue;

    /// <summary>How many widths of a piece stay between a pond and a Cluster or a place kept free, so that none opens a way into one.</summary>
    private const float ClearWidths = 2f;

    /// <summary>How far apart the middles of two neighbours are at most, in widths of a piece.</summary>
    private const float NeighbourWidths = 1.5f;

    /// <summary>How many widths of a piece stay between two groups.</summary>
    private const float GapWidths = 3f;

    /// <summary>How often a place for a group is drawn, for each that is wanted.</summary>
    private const int DrawsPerGroup = 8;

    public static GeneratedFill Among(MapDraft draft, GeneratedFill laid, IReadOnlyList<FillRecord> groups, FrozenWaterRecord? water, int seed, int attempt)
    {
        FillRecord[] mine = [.. groups.Where(fill => fill.Among?.Fill == laid.Fill)];
        if ((mine.Length == 0 && water == null) || laid.Pieces.Count == 0)
        {
            return laid;
        }

        MapRandom random = new(MapRandom.DeriveAttemptSeed(seed ^ Salt, attempt));
        Plot plot = new(draft, laid);
        for (int i = 0; i < mine.Length; i++)
        {
            FillGroupRecord rule = mine[i].Among!;
            int left = (int)((long)laid.Pieces.Count * rule.PerMille / 1000);
            left -= plot.GrowNearHqs(rule, (byte)(i + 1));
            plot.GrowElsewhere(rule, (byte)(i + 1), left, random);
        }

        GeneratedFill grouped = mine.Length == 0 ? laid : laid.With([.. mine.Select(fill => fill.Id)], [.. plot.Kinds.Select(kind => kind)]);
        return water == null ? grouped : Freeze(draft, grouped, plot, water, new MapRandom(MapRandom.DeriveAttemptSeed(seed ^ WaterSalt, attempt)));
    }

    /// <summary>Lays ponds where clumps of pieces stood. They only open ground, so every way stays as short as it was, and some get shorter.</summary>
    private static GeneratedFill Freeze(MapDraft draft, GeneratedFill laid, Plot plot, FrozenWaterRecord water, MapRandom random)
    {
        FillGroupRecord rule = new(laid.Fill, water.PerMille, water.Least, water.Most, water.NearHq, water.HqReach);
        float width = laid.FootprintCells * MapTerrain.CellSize;
        bool[] isShut = ShutPockets(draft, laid);
        plot.KeepOff([.. laid.Pieces.Select(piece => LiesBesideSomething(draft, piece, width * (0.5f + ClearWidths)) || BordersOn(draft.Terrain, isShut, piece, width * 0.5f))]);
        int left = (int)((long)laid.Pieces.Count * rule.PerMille / 1000);
        left -= plot.GrowNearHqs(rule, Water, water.HqFrom);
        plot.GrowElsewhere(rule, Water, left, random);
        bool[] isGone = [.. plot.Kinds.Select(kind => kind == Water)];
        for (int piece = 0; piece < isGone.Length; piece++)
        {
            foreach (int cell in isGone[piece] ? laid.CellsUnder(piece, draft.Terrain) : [])
            {
                draft.Terrain.SetWater(cell);
            }
        }

        return laid.Without(isGone, draft.Terrain);
    }

    /// <summary>The open ground that one only gets to over a place kept free. A pond that opened it would lead everybody over that place, and shut them out once something stands there.</summary>
    private static bool[] ShutPockets(MapDraft draft, GeneratedFill laid)
    {
        MapTerrain terrain = draft.Terrain;
        bool[] isShut = [.. Enumerable.Range(0, terrain.CellCount).Select(cell => terrain.IsWalkable(cell) && !laid.Covers(cell))];
        foreach (ReservedPlace place in draft.Reserved)
        {
            terrain.CellRange(place.Position, place.Size.X * 0.5f, place.Size.Y * 0.5f, out int minX, out int maxX, out int minZ, out int maxZ);
            for (int z = SimMath.Max(0, minZ); z <= SimMath.Min(terrain.CellsZ - 1, maxZ); z++)
            {
                for (int x = SimMath.Max(0, minX); x <= SimMath.Min(terrain.CellsX - 1, maxX); x++)
                {
                    isShut[terrain.Index(x, z)] = false;
                }
            }
        }

        Stack<int> open = new();
        foreach (SideId side in draft.Sides)
        {
            Reach(draft.HqCell(side));
        }

        while (open.TryPop(out int cell))
        {
            int x = cell % terrain.CellsX;
            int z = cell / terrain.CellsX;
            foreach ((int besideX, int besideZ) in new[] { (x - 1, z), (x + 1, z), (x, z - 1), (x, z + 1) })
            {
                if (besideX >= 0 && besideZ >= 0 && besideX < terrain.CellsX && besideZ < terrain.CellsZ && terrain.Index(besideX, besideZ) is int beside && isShut[beside] && terrain.CanStep(cell, beside))
                {
                    Reach(beside);
                }
            }
        }

        return isShut;

        void Reach(int cell)
        {
            isShut[cell] = false;
            open.Push(cell);
        }
    }

    /// <summary>True when a marked cell lies under or right beside the piece that reaches <paramref name="half"/> to each side.</summary>
    private static bool BordersOn(MapTerrain terrain, bool[] isMarked, Vector3 piece, float half)
    {
        float reach = half + (MapTerrain.CellSize * 0.5f);
        terrain.CellRange(piece, reach, reach, out int minX, out int maxX, out int minZ, out int maxZ);
        for (int z = SimMath.Max(0, minZ); z <= SimMath.Min(terrain.CellsZ - 1, maxZ); z++)
        {
            for (int x = SimMath.Max(0, minX); x <= SimMath.Min(terrain.CellsX - 1, maxX); x++)
            {
                if (isMarked[terrain.Index(x, z)])
                {
                    return true;
                }
            }
        }

        return false;
    }

    private static bool LiesBesideSomething(MapDraft draft, Vector3 piece, float reach) =>
        draft.Reserved.Any(place => SimMath.Max(SimMath.Abs(place.Position.X - piece.X) - (place.Size.X * 0.5f), SimMath.Abs(place.Position.Z - piece.Z) - (place.Size.Y * 0.5f)) < reach)
        || draft.Clusters.Any(cluster => cluster.Deposits.Any(deposit => SimMath.Length(new Vector2(deposit.X - piece.X, deposit.Z - piece.Z)) < reach + 1f));

    /// <summary>The pieces of the fill, which of them lie beside each other, and what each has become.</summary>
    private sealed class Plot
    {
        private readonly IReadOnlyList<Vector3> _pieces;
        private readonly Vector3[] _hqs;
        private readonly List<int>[] _beside;
        private readonly bool[] _isAtEdge;
        private readonly float _gap;
        private bool[]? _isKeptOff;

        public Plot(MapDraft draft, GeneratedFill laid)
        {
            _pieces = laid.Pieces;
            _hqs = [.. draft.Sides.Select(draft.HqPosition)];
            _gap = laid.FootprintCells * MapTerrain.CellSize * GapWidths;
            Kinds = new byte[_pieces.Count];
            _beside = Neighbours(laid.FootprintCells * MapTerrain.CellSize * NeighbourWidths);
            bool[] isOpen = [.. Enumerable.Range(0, draft.Terrain.CellCount).Select(cell => draft.Terrain.IsWalkable(cell) && !laid.Covers(cell))];
            _isAtEdge = [.. _pieces.Select(piece => BordersOn(draft.Terrain, isOpen, piece, laid.FootprintCells * MapTerrain.CellSize * 0.5f))];
        }

        /// <summary>For each piece 0, or which of the groups has it, counted from 1.</summary>
        public byte[] Kinds { get; }

        /// <summary>Leaves the pieces marked in <paramref name="pieces"/> as they are from now on.</summary>
        public void KeepOff(bool[] pieces) => _isKeptOff = pieces;

        private bool IsUnused(int piece) => Kinds[piece] == 0 && _isKeptOff?[piece] != true;

        /// <summary>Has one group grow near every HQ, as large at each, from the nearest piece that somebody can walk up to. Returns how many pieces they have together.</summary>
        public int GrowNearHqs(FillGroupRecord rule, byte kind, float from = 0f)
        {
            if (rule.NearHq == 0)
            {
                return 0;
            }

            List<int>[] grown = [.. _hqs.Select((hq, i) => Nearest(hq, i, rule, from) is int start ? Group(start, rule.NearHq, piece => HqNearest(piece) == i && IsUnused(piece)) : [])];
            int each = grown.Min(group => group.Count);
            foreach (int piece in grown.SelectMany(group => group.Take(each)))
            {
                Kinds[piece] = kind;
            }

            return each * _hqs.Length;
        }

        /// <summary>Has groups grow where no HQ has them in reach, until <paramref name="left"/> pieces are used or there is no room for more.</summary>
        public void GrowElsewhere(FillGroupRecord rule, byte kind, int left, MapRandom random)
        {
            int draws = DrawsPerGroup * left / rule.Least;
            for (int draw = 0; draw < draws && left >= rule.Least; draw++)
            {
                int start = random.Next(0, _pieces.Count);
                int size = SimMath.Min(left, random.Next(rule.Least, rule.Most + 1));
                if (!IsFree(start))
                {
                    continue;
                }

                List<int> group = Group(start, size, IsFree);
                if (group.Count < rule.Least)
                {
                    continue;
                }

                group.ForEach(piece => Kinds[piece] = kind);
                left -= group.Count;
            }

            bool IsFree(int piece) => IsUnused(piece) && DistanceToHq(piece) > rule.HqReach && !HasGroupNear(piece);
        }

        /// <summary>Up to <paramref name="size"/> pieces that hang together, those nearest to <paramref name="start"/> first.</summary>
        private List<int> Group(int start, int size, System.Predicate<int> mayJoin)
        {
            List<int> group = [];
            HashSet<int> seen = [start];
            PriorityQueue<int, (float, int)> next = new();
            next.Enqueue(start, (0f, start));
            while (group.Count < size && next.TryDequeue(out int piece, out _))
            {
                group.Add(piece);
                foreach (int beside in _beside[piece])
                {
                    if (seen.Add(beside) && mayJoin(beside))
                    {
                        next.Enqueue(beside, (Flat(_pieces[beside], _pieces[start]), beside));
                    }
                }
            }

            return group;
        }

        private int? Nearest(Vector3 hq, int number, FillGroupRecord rule, float from)
        {
            int? best = null;
            for (int piece = 0; piece < _pieces.Count; piece++)
            {
                if (_isAtEdge[piece] && IsUnused(piece) && HqNearest(piece) == number && Flat(_pieces[piece], hq) is float distance && distance >= from && distance <= rule.HqReach
                    && (best is not int known || distance < Flat(_pieces[known], hq)))
                {
                    best = piece;
                }
            }

            return best;
        }

        private int HqNearest(int piece)
        {
            int best = 0;
            for (int i = 1; i < _hqs.Length; i++)
            {
                best = Flat(_pieces[piece], _hqs[i]) < Flat(_pieces[piece], _hqs[best]) ? i : best;
            }

            return best;
        }

        private float DistanceToHq(int piece) => Flat(_pieces[piece], _hqs[HqNearest(piece)]);

        private bool HasGroupNear(int piece)
        {
            for (int other = 0; other < Kinds.Length; other++)
            {
                if (Kinds[other] != 0 && Flat(_pieces[other], _pieces[piece]) <= _gap)
                {
                    return true;
                }
            }

            return false;
        }

        private List<int>[] Neighbours(float reach)
        {
            List<int>[] beside = [.. _pieces.Select(_ => new List<int>())];
            Dictionary<(int, int), List<int>> squares = [];
            for (int piece = 0; piece < _pieces.Count; piece++)
            {
                (int x, int z) = ((int)SimMath.Floor(_pieces[piece].X / reach), (int)SimMath.Floor(_pieces[piece].Z / reach));
                for (int near = 0; near < 9; near++)
                {
                    foreach (int other in squares.GetValueOrDefault((x + (near % 3) - 1, z + (near / 3) - 1)) ?? [])
                    {
                        // On another level it is no neighbour: a cliff lies between them.
                        if (Flat(_pieces[piece], _pieces[other]) <= reach && SimMath.Abs(_pieces[piece].Y - _pieces[other].Y) < 1f)
                        {
                            beside[piece].Add(other);
                            beside[other].Add(piece);
                        }
                    }
                }

                if (!squares.TryGetValue((x, z), out List<int>? square))
                {
                    squares[(x, z)] = square = [];
                }

                square.Add(piece);
            }

            return beside;
        }

        private static float Flat(Vector3 a, Vector3 b) => SimMath.Length(new Vector2(a.X - b.X, a.Z - b.Z));
    }
}
