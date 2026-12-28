using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using NexusClash.Simulation.Buildings;

namespace NexusClash.Simulation.MapGeneration;

/// <summary>Puts the pieces of a fill on the ground it covers.</summary>
internal sealed partial class FillPlot
{
    /// <summary>How many cells a stretch of pieces runs before its direction changes.</summary>
    private const int StretchCells = 10;

    /// <summary>How many cells stay free all round a piece in a thin part.</summary>
    private const int ThinGap = 1;

    /// <summary>Cells under a piece.</summary>
    private readonly bool[] _planted;

    /// <summary>First cells of pieces.</summary>
    private readonly bool[] _starts;

    /// <summary>The most pieces side by side along an edge of the Map: more would show where it ends.</summary>
    private const int MostInEdgeRow = 5;

    /// <summary>How near to an edge that counts, in cells between it and the piece.</summary>
    private const int EdgeRowReach = 4;

    /// <summary>The first cell of each piece.</summary>
    private readonly List<int> _pieces = [];

    public bool IsPlanted(int cell) => _planted[cell];

    public IEnumerable<GroundRect> Footprints() => _pieces.Select(piece => GroundRect.Around(MiddleOf(piece), Fill.Footprint));

    /// <summary>Plants the closed parts as close as pieces go and the thin ones with room between, and then closes every gap that leads through a closed part.</summary>
    public void Plant()
    {
        int[] shuffled = [.. Enumerable.Range(0, _covered.Length).Where(cell => _covered[cell])];
        for (int i = shuffled.Length - 1; i > 0; i--)
        {
            int other = _random.Next(0, i + 1);
            (shuffled[i], shuffled[other]) = (shuffled[other], shuffled[i]);
        }

        int[] fromEdge = ChamferDistance.From(_cellsX, _cellsZ, cell => !_terrain.IsInside(cell), borderIsSource: true);
        bool IsClearOfEdge(int cell) => fromEdge[cell] > _layout.EdgeInset * GroundDistanceField.StraightCost * Ruggedness(cell);
        // Along the edge of the Map no rows: they would show it as the end of a board.
        int edge = (_layout.EdgeInset + Fill.FootprintCells) * GroundDistanceField.StraightCost;
        foreach (int cell in Rows().Where(cell => fromEdge[cell] > edge && fromEdge[cell + ((Fill.FootprintCells - 1) * (_cellsX + 1))] > edge).Concat(shuffled))
        {
            if (Fits(cell, under => _closed[under] && !_planted[under] && IsClearOfEdge(under)))
            {
                Put(cell);
            }
        }

        foreach (int cell in shuffled)
        {
            if (Fits(cell, under => _covered[under] && !_closed[under] && IsClearOfEdge(under)) && HasRoomRound(cell))
            {
                Put(cell);
            }
        }

        CloseGaps();
        _pieces.Sort();
    }

    /// <summary>How far from the edge something begins to grow at a spot, from not at all to as far as anywhere: one spot in three right at it.</summary>
    private float Ruggedness(int cell) => SimMath.Clamp((float)(_ragged[cell] * 2) - 0.6f, 0f, 1f);

    /// <summary>The places of pieces in short rows, whose direction and beginning change from stretch to stretch and which bend with the ground: close, but no pattern.</summary>
    private IEnumerable<int> Rows()
    {
        int size = Fill.FootprintCells;
        int columns = (_cellsX / StretchCells) + 2;
        int[] turns = new int[columns * ((_cellsZ / StretchCells) + 2)];
        for (int i = 0; i < turns.Length; i++)
        {
            turns[i] = _random.Next(0, 2 * size);
        }

        int TurnAt(int cell)
        {
            int x = (int)(_terrain.XOf(cell) + (5 * _lie[cell])) / StretchCells;
            int z = (int)(_terrain.ZOf(cell) + (5 * _ragged[cell])) / StretchCells;
            return turns[(z * columns) + x];
        }

        for (int cell = 0; cell < _closed.Length; cell++)
        {
            if (_closed[cell] && TurnAt(cell) is int turn && turn % 2 == 0 && (_terrain.ZOf(cell) + (turn / 2)) % size == 0)
            {
                yield return cell;
            }
        }

        for (int x = 0; x < _cellsX; x++)
        {
            for (int z = 0; z < _cellsZ; z++)
            {
                int cell = _terrain.Index(x, z);
                if (_closed[cell] && TurnAt(cell) is int turn && turn % 2 == 1 && (x + (turn / 2)) % size == 0)
                {
                    yield return cell;
                }
            }
        }
    }

    /// <summary>True when a piece whose first cell is <paramref name="cell"/> stands on one level, and <paramref name="isFree"/> of every cell under it.</summary>
    private bool Fits(int cell, Func<int, bool> isFree)
    {
        int x = _terrain.XOf(cell);
        int z = _terrain.ZOf(cell);
        if (x + Fill.FootprintCells > _cellsX || z + Fill.FootprintCells > _cellsZ)
        {
            return false;
        }

        foreach (int under in Under(cell))
        {
            if (!isFree(under) || _terrain.LevelAt(under) != _terrain.LevelAt(cell))
            {
                return false;
            }
        }

        return !EndsUpInEdgeRow(cell);
    }

    private bool EndsUpInEdgeRow(int cell)
    {
        int size = Fill.FootprintCells;
        int x = _terrain.XOf(cell);
        int z = _terrain.ZOf(cell);
        return ((SimMath.Min(x, _cellsX - size - x) < EdgeRowReach) && Row(z, _cellsZ, along => _terrain.Index(x, along)) > MostInEdgeRow)
            || ((SimMath.Min(z, _cellsZ - size - z) < EdgeRowReach) && Row(x, _cellsX, along => _terrain.Index(along, z)) > MostInEdgeRow);

        // How many would stand in line with one at a place, each no further from the last than a piece is wide.
        int Row(int at, int cells, Func<int, int> cellAt)
        {
            int count = 1;
            foreach (int way in (int[])[-1, 1])
            {
                int last = at;
                for (int along = at + way; along >= 0 && along < cells && SimMath.Abs(along - last) <= size; along += way)
                {
                    if (_starts[cellAt(along)])
                    {
                        count++;
                        last = along;
                    }
                }
            }

            return count;
        }
    }

    private bool HasRoomRound(int cell)
    {
        int size = Fill.FootprintCells;
        for (int z = SimMath.Max(0, _terrain.ZOf(cell) - ThinGap); z < SimMath.Min(_cellsZ, _terrain.ZOf(cell) + size + ThinGap); z++)
        {
            for (int x = SimMath.Max(0, _terrain.XOf(cell) - ThinGap); x < SimMath.Min(_cellsX, _terrain.XOf(cell) + size + ThinGap); x++)
            {
                if (_planted[_terrain.Index(x, z)])
                {
                    return false;
                }
            }
        }

        return true;
    }

    private void Put(int cell)
    {
        foreach (int under in Under(cell))
        {
            _planted[under] = true;
        }

        _pieces.Add(cell);
        _starts[cell] = true;
    }

    private IEnumerable<int> Under(int cell)
    {
        for (int dz = 0; dz < Fill.FootprintCells; dz++)
        {
            for (int dx = 0; dx < Fill.FootprintCells; dx++)
            {
                yield return cell + (dz * _cellsX) + dx;
            }
        }
    }

    /// <summary>
    /// Whoever gets further into a closed part than <see cref="ClosedDepth"/> finds one more piece in the way, which may stand on the edge of its neighbours. Where none can stand, the ground is no longer closed.
    /// </summary>
    private void CloseGaps()
    {
        bool[] deep = Deep();
        while (true)
        {
            // Only where somebody steps in: what lies behind is shut off then.
            bool[] reached = Flood(_draft.HqCells, cell => !_planted[cell] && !deep[cell]);
            int[] ways = [.. Enumerable.Range(0, deep.Length).Where(cell => deep[cell] && !_planted[cell] && Beside(cell).Any(before => reached[before] && !deep[before] && _terrain.CanStep(before, cell)))];
            bool isOpened = false;
            foreach (int cell in ways.Where(cell => !_planted[cell]))
            {
                if (BestPlug(cell) is int plug)
                {
                    Put(plug);
                }
                else
                {
                    _closed[cell] = false;
                    isOpened = true;
                }
            }

            if (ways.Length == 0)
            {
                return;
            }

            if (isOpened)
            {
                deep = Deep();
            }
        }
    }

    /// <summary>The place for a piece on <paramref name="cell"/> that covers the most free ground; null when none stands there on closed ground of one level.</summary>
    private int? BestPlug(int cell)
    {
        int size = Fill.FootprintCells;
        int? best = null;
        int most = 0;
        for (int dz = 0; dz < size; dz++)
        {
            for (int dx = 0; dx < size; dx++)
            {
                int first = cell - (dz * _cellsX) - dx;
                if (_terrain.XOf(cell) < dx || first < 0 || !Fits(first, under => _closed[under]))
                {
                    continue;
                }

                int free = Under(first).Count(under => !_planted[under]);
                if (free > most)
                {
                    best = first;
                    most = free;
                }
            }
        }

        return best;
    }

    /// <summary>The closed cells more than <see cref="ClosedDepth"/> steps from any ground that isn't.</summary>
    private bool[] Deep()
    {
        bool[] deep = [.. _closed];
        for (int step = 0; step < ClosedDepth; step++)
        {
            bool[] before = [.. deep];
            for (int cell = 0; cell < deep.Length; cell++)
            {
                if (before[cell] && IsBesideShallow(cell, before))
                {
                    deep[cell] = false;
                }
            }
        }

        return deep;
    }

    private bool IsBesideShallow(int cell, bool[] deep)
    {
        int x = _terrain.XOf(cell);
        int z = _terrain.ZOf(cell);
        for (int nextZ = SimMath.Max(0, z - 1); nextZ <= SimMath.Min(_cellsZ - 1, z + 1); nextZ++)
        {
            for (int nextX = SimMath.Max(0, x - 1); nextX <= SimMath.Min(_cellsX - 1, x + 1); nextX++)
            {
                int next = _terrain.Index(nextX, nextZ);
                if (!deep[next] && _terrain.CanStep(cell, next))
                {
                    return true;
                }
            }
        }

        return false;
    }

    /// <summary>True when a Unit still walks along every way and to everything that has to be reached, with room to spare beside each piece.</summary>
    public bool IsJoined()
    {
        for (int cell = 0; cell < _planted.Length; cell++)
        {
            _open[cell] = !_planted[cell];
        }

        _joined = null;
        Spread(CornerOf(_draft.HqPosition(_draft.Sides[0])));
        return _ways.All(way => way.Points.All(point => _joined![CornerOf(point)])) && _ground.Errands.All(IsReached);
    }

    private Vector3 MiddleOf(int piece)
    {
        Vector2 half = Fill.Footprint * 0.5f;
        Vector3 first = _terrain.CellCenter(piece);
        return _terrain.OnGround(new Vector3(first.X + half.X - (BuildGrid.CellSize * 0.5f), 0f, first.Z + half.Y - (BuildGrid.CellSize * 0.5f)));
    }

    /// <summary>How far it is from an HQ at <paramref name="hq"/> to the nearest piece, by <paramref name="walk"/>, in metres.</summary>
    public float WayToFirstPiece(Vector3 hq, GroundDistanceField walk)
    {
        float least = float.PositiveInfinity;
        foreach (Vector3 piece in _pieces.Select(MiddleOf).OrderBy(piece => FlatDistance(piece, hq)))
        {
            if (FlatDistance(piece, hq) - Fill.Footprint.X - _draft.Rules.InteractionReach > least)
            {
                break;
            }

            least = SimMath.Min(least, walk.ApproachMeters(piece, Fill.Footprint, _draft.Rules.InteractionReach));
        }

        return least;
    }

    /// <summary>How far the nearest piece is from an HQ at <paramref name="hq"/> in a straight line, in metres.</summary>
    public float DistanceToFirstPiece(Vector3 hq) => _pieces.Select(piece => FlatDistance(MiddleOf(piece), hq)).DefaultIfEmpty(float.PositiveInfinity).Min();

    /// <summary>How many pieces the best site for a Resource Station has in its reach, no further from an HQ at <paramref name="hq"/> than its Starter Clusters may be.</summary>
    public int MostInReach(Vector3 hq, GroundDistanceField walk)
    {
        Vector3[] near = [.. _pieces.Select(MiddleOf).Where(piece => IsNearHq(piece, hq))];
        return SitesNear(near, walk).Select(site => near.Count(piece => IsInReach(piece, site))).DefaultIfEmpty(0).Max();
    }

    /// <summary>Takes pieces from the edges of the woods near an HQ, those furthest from it first, until no site for a Resource Station has more than <paramref name="most"/> in reach.</summary>
    public void CutBack(Vector3 hq, GroundDistanceField walk, int most)
    {
        List<int> near = [.. _pieces.Where(piece => IsNearHq(MiddleOf(piece), hq)).OrderByDescending(piece => FlatDistance(MiddleOf(piece), hq)).ThenBy(piece => piece)];
        foreach (Vector3 site in SitesNear([.. near.Select(MiddleOf)], walk).ToArray())
        {
            int inReach = near.Count(piece => IsInReach(MiddleOf(piece), site));
            while (inReach > most)
            {
                int edge = near.FindIndex(piece => IsInReach(MiddleOf(piece), site) && IsAtEdge(piece));
                if (edge < 0)
                {
                    break;
                }

                Fell(near[edge]);
                near.RemoveAt(edge);
                inReach--;
            }
        }

        CloseGaps();
        _pieces.Sort();
    }

    /// <summary>How far from their Station Workers go to a piece.</summary>
    private float StationReach => Fill.StationReach > 0f ? Fill.StationReach : _draft.Rules.StationReach;

    private bool IsNearHq(Vector3 piece, Vector3 hq) => FlatDistance(piece, hq) <= _draft.Rules.StarterClusterMaxDistance + StationReach;

    private bool IsInReach(Vector3 piece, Vector3 site) => FlatDistance(piece, site) <= StationReach;

    /// <summary>Where a Resource Station fits between the pieces <paramref name="near"/> an HQ and is no further from it than its Starter Clusters may be.</summary>
    private IEnumerable<Vector3> SitesNear(Vector3[] near, GroundDistanceField walk)
    {
        MapGenerationRules rules = _draft.Rules;
        Vector3[] deposits = [.. _draft.Clusters.SelectMany(cluster => cluster.Deposits)];
        for (int cell = 0; cell < _planted.Length; cell++)
        {
            Vector3 at = _terrain.CellCenter(cell);
            if (!_planted[cell] && walk.CostAt(cell) <= rules.StarterClusterMaxDistance * GroundDistanceField.StraightCost && StationRoom.Fits(_terrain, rules, at, deposits)
                && !near.Any(piece => SimMath.Abs(piece.X - at.X) < (rules.StationFootprint.X + Fill.Footprint.X) * 0.5f && SimMath.Abs(piece.Z - at.Z) < (rules.StationFootprint.Y + Fill.Footprint.Y) * 0.5f))
            {
                yield return at;
            }
        }
    }

    /// <summary>True when a piece stands beside ground that isn't covered.</summary>
    private bool IsAtEdge(int piece) => Under(piece).Any(under => Beside(under).Any(next => !_covered[next] && _terrain.IsWalkable(next)));

    /// <summary>Takes a piece away for good and opens the ground under it, but for what is under another too.</summary>
    private void Fell(int piece)
    {
        _pieces.Remove(piece);
        _starts[piece] = false;
        foreach (int under in Under(piece))
        {
            _planted[under] = false;
        }

        foreach (int other in _pieces.Where(other => SimMath.Abs(_terrain.XOf(other) - _terrain.XOf(piece)) < Fill.FootprintCells && SimMath.Abs(_terrain.ZOf(other) - _terrain.ZOf(piece)) < Fill.FootprintCells))
        {
            foreach (int under in Under(other))
            {
                _planted[under] = true;
            }
        }

        foreach (int under in Under(piece).Where(under => !_planted[under]))
        {
            _covered[under] = false;
            _closed[under] = false;
        }
    }
}
