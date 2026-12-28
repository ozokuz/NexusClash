using System;
using System.Collections.Generic;
using System.Linq;

namespace NexusClash.Simulation.MapGeneration;

/// <summary>
/// A fill whose pieces join into one mass (<see cref="Definitions.FillRecord.IsMass"/>): every cell it covers lies under a piece, so it is closed right up to its edge and nobody finds a gap in it.
/// </summary>
internal sealed partial class FillPlot
{
    /// <summary>A mass of fewer pieces than this is left out: it would stand about like a boulder.</summary>
    private const int LeastMassPieces = 8;

    /// <summary>How near to the edge of the Map a mass comes most easily, in cells, and by how much, in shares of the whole range of <see cref="_lie"/>: it goes on beyond the edge there.</summary>
    private const int EdgeBelt = 4;
    private const double EdgeBonus = 0.4;

    /// <summary>Open ground narrower than so many cells, that nothing needs, is closed: from above it would hardly show.</summary>
    private const int NarrowestGap = 3;

    /// <summary>For each cell whether a piece that begins there stands on one level; made when it is first needed.</summary>
    private bool[]? _levelSquares;

    /// <summary>Leaves only the covered ground that whole pieces fill, closes slits between them and drops what is too small.</summary>
    private void MakeWhole()
    {
        FillWithPieces(cell => _covered[cell]);
        bool[] wide = WhereSquaresFit(NarrowestGap, cell => !_covered[cell] && _terrain.IsWalkable(cell), isOnOneLevel: false);
        FillWithPieces(cell => _covered[cell] || (!wide[cell] && CanCover(cell)));
        int least = LeastMassPieces * Fill.FootprintCells * Fill.FootprintCells;
        foreach (List<int> part in PartsOf(cell => _covered[cell]).Where(part => part.Count < least))
        {
            part.ForEach(cell => _covered[cell] = false);
        }
    }

    private void FillWithPieces(Func<int, bool> isChosen) => WhereSquaresFit(Fill.FootprintCells, isChosen, isOnOneLevel: true).CopyTo(_covered, 0);

    /// <summary>The cells that lie in some square of <paramref name="width"/> cells full of those chosen.</summary>
    private bool[] WhereSquaresFit(int width, Func<int, bool> isChosen, bool isOnOneLevel)
    {
        int more = width - 1;
        CellCounts missing = new(_cellsX, _cellsZ, cell => !isChosen(cell));
        bool[] isLevel = isOnOneLevel ? _levelSquares ??= [.. Enumerable.Range(0, _terrain.CellCount).Select(IsOnOneLevel)] : [];
        CellCounts squares = new(_cellsX, _cellsZ, first => _terrain.XOf(first) + more < _cellsX && _terrain.ZOf(first) + more < _cellsZ && (!isOnOneLevel || isLevel[first])
            && missing.In(_terrain.XOf(first), _terrain.XOf(first) + more, _terrain.ZOf(first), _terrain.ZOf(first) + more) == 0);
        bool[] fits = new bool[_terrain.CellCount];
        for (int cell = 0; cell < fits.Length; cell++)
        {
            int x = _terrain.XOf(cell);
            int z = _terrain.ZOf(cell);
            fits[cell] = squares.In(x - more, x, z - more, z) > 0;
        }

        return fits;
    }

    /// <summary>True when a piece whose first cell is <paramref name="first"/> would stand on one level.</summary>
    private bool IsOnOneLevel(int first) => _terrain.XOf(first) + Fill.FootprintCells <= _cellsX && _terrain.ZOf(first) + Fill.FootprintCells <= _cellsZ
        && Under(first).All(cell => _terrain.LevelAt(cell) == _terrain.LevelAt(first));

    /// <summary>
    /// Lays pieces until none of the mass is bare: row by row each on the first bare cell, where it covers the most. Along the edge some lie partly on others; one that others cover all of is left out.
    /// </summary>
    private void PlantMass()
    {
        int size = Fill.FootprintCells;
        int[] over = new int[_covered.Length];
        List<int> laid = [];
        for (int cell = 0; cell < _covered.Length; cell++)
        {
            if (_covered[cell] && over[cell] == 0)
            {
                int best = Corners(cell).Where(FitsInMass).MaxBy(first => Under(first).Count(under => over[under] == 0));
                laid.Add(best);
                foreach (int under in Under(best))
                {
                    over[under]++;
                }
            }
        }

        foreach (int first in laid)
        {
            if (Under(first).All(under => over[under] > 1))
            {
                foreach (int under in Under(first))
                {
                    over[under]--;
                }
            }
            else
            {
                Put(first);
            }
        }

        // The first cells of the pieces that would lie on a cell.
        IEnumerable<int> Corners(int cell) => Enumerable.Range(0, size * size).Where(back => _terrain.XOf(cell) >= back % size && _terrain.ZOf(cell) >= back / size).Select(back => cell - (back / size * _cellsX) - (back % size));
    }

    private bool FitsInMass(int first) => _levelSquares![first] && Under(first).All(cell => _covered[cell]);
}
