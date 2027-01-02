using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using NexusClash.Simulation.MapGeneration;

namespace NexusClash.Simulation.Tests.Shared;

/// <summary>What is measured on a Map with a fill, without the generator's own checks.</summary>
internal static class FilledMapChecks
{
    /// <summary>How far somebody may get into a closed part, in metres from the nearest ground that isn't closed.</summary>
    private const float MostDepth = 3f;

    public static Vector3[] Hqs(GeneratedMap map) => [.. Enumerable.Range(0, map.HqCount).Select(side => map.GetHqPosition((SideId)side))];

    /// <summary>The closed cells whose middle is further than <see cref="MostDepth"/> from the middle of every walkable cell on the same level that isn't closed.</summary>
    public static IEnumerable<int> Deep(GeneratedMap map)
    {
        MapTerrain terrain = map.Terrain;
        const int reach = (int)MostDepth;
        for (int cell = 0; cell < terrain.CellCount; cell++)
        {
            if (map.Fill!.IsClosed(cell) && !HasOpenNear(cell))
            {
                yield return cell;
            }
        }

        bool HasOpenNear(int cell)
        {
            for (int dz = -reach; dz <= reach; dz++)
            {
                for (int dx = -reach; dx <= reach; dx++)
                {
                    int x = terrain.XOf(cell) + dx;
                    int z = terrain.ZOf(cell) + dz;
                    if ((dx * dx) + (dz * dz) <= MostDepth * MostDepth && terrain.IsWalkable(x, z) && !map.Fill!.IsClosed(terrain.Index(x, z)) && terrain.LevelAt(terrain.Index(x, z)) == terrain.LevelAt(cell))
                    {
                        return true;
                    }
                }
            }

            return false;
        }
    }

    /// <summary>The closed cells that lie in no closed square of five cells: nobody could be kept out of there. Ground nobody walks on fills a square as well.</summary>
    public static IEnumerable<int> TooNarrow(GeneratedMap map)
    {
        const int width = 5;
        MapTerrain terrain = map.Terrain;
        return Enumerable.Range(0, terrain.CellCount).Where(cell => map.Fill!.IsClosed(cell)
            && !Enumerable.Range(0, width * width).Any(at => IsFull(terrain.XOf(cell) - (at % width), terrain.ZOf(cell) - (at / width))));

        bool IsFull(int minX, int minZ) => Enumerable.Range(0, width * width).All(at => minX + (at % width) is int x && minZ + (at / width) is int z
            && (!terrain.IsWalkable(x, z) || map.Fill!.IsClosed(terrain.Index(x, z))));
    }

    /// <summary>The cells the fill covers that lie under no piece.</summary>
    public static IEnumerable<int> Bare(GeneratedMap map)
    {
        MapTerrain terrain = map.Terrain;
        float half = map.Fill!.FootprintCells * 0.5f;
        return Enumerable.Range(0, terrain.CellCount).Where(cell => map.Fill.Covers(cell)
            && !map.Fill.Pieces.Any(piece => System.MathF.Abs(piece.X - terrain.CellCenter(cell).X) < half && System.MathF.Abs(piece.Z - terrain.CellCenter(cell).Z) < half));
    }

    /// <summary>
    /// The longest part of the outline of the mass that runs along one line, in metres, and where: every bit of it lies within 0.75 m of the line between its ends, so the steps of a slanted side count as straight.
    /// Only sides towards open ground that one walks onto from there count, and not those a cliff, a wall, the edge of the Map or a pond makes.
    /// </summary>
    public static (float Metres, Vector3 At) LongestStraightSide(GeneratedMap map)
    {
        const float offLine = 0.75f;
        const int mostSteps = 60;
        MapTerrain terrain = map.Terrain;
        // Each bit of outline is the edge of one cell, and leads on round the mass with the mass on its left.
        ILookup<(int X, int Z), ((int X, int Z) From, (int X, int Z) To)> bits = Enumerable.Range(0, terrain.CellCount).Where(map.Fill!.Covers).SelectMany(cell =>
        {
            (int x, int z) = (terrain.XOf(cell), terrain.ZOf(cell));
            (int X, int Z)[] corners = [(x, z), (x + 1, z), (x + 1, z + 1), (x, z + 1)];
            (int X, int Z)[] beside = [(x, z - 1), (x + 1, z), (x, z + 1), (x - 1, z)];
            return Enumerable.Range(0, 4).Where(way => terrain.IsWalkable(beside[way].X, beside[way].Z) && terrain.Index(beside[way].X, beside[way].Z) is int next && !map.Fill.Covers(next) && !terrain.IsWater(next) && terrain.CanStep(cell, next))
                .Select(way => (corners[way], corners[(way + 1) % 4]));
        }).ToLookup(bit => bit.Item1);
        (float Metres, Vector3 At) longest = default;
        foreach (((int X, int Z) from, (int X, int Z) to) in bits.SelectMany(bit => bit))
        {
            List<Vector2> middles = [Middle(from, to)];
            for (((int X, int Z) before, (int X, int Z) at) = (from, to); middles.Count < mostSteps && bits[at].Any();)
            {
                // Where two masses meet at a corner it stays with its own.
                (int X, int Z) next = bits[at].MaxBy(bit => ((at.X - before.X) * (bit.To.Z - at.Z)) - ((at.Z - before.Z) * (bit.To.X - at.X))).To;
                (before, at) = (at, next);
                middles.Add(Middle(before, at));
                Vector2 line = middles[^1] - middles[0];
                float metres = line.Length() + 1f;
                if (metres > longest.Metres && middles.TrueForAll(middle => System.MathF.Abs((line.X * (middle - middles[0]).Y) - (line.Y * (middle - middles[0]).X)) <= offLine * line.Length()))
                {
                    longest = (metres, new Vector3(terrain.Origin.X + middles[0].X, 0f, terrain.Origin.Y + middles[0].Y));
                }
            }
        }

        return longest;

        static Vector2 Middle((int X, int Z) from, (int X, int Z) to) => new((from.X + to.X) * 0.5f, (from.Z + to.Z) * 0.5f);
    }

    /// <summary>What share of the pieces stand in a line along the grid with at least <paramref name="least"/> in all, each as far from the next, at no more than twice their width.</summary>
    public static float ShareInLines(GeneratedMap map, int least)
    {
        // In half metres: the middle of a piece may lie on a corner or in a cell.
        HashSet<(int X, int Z)> pieces = [.. map.Fill!.Pieces.Select(piece => ((int)System.MathF.Round(piece.X * 2f), (int)System.MathF.Round(piece.Z * 2f)))];
        int cells = map.Fill.FootprintCells;
        return pieces.Count(piece => Enumerable.Range(cells, cells + 1).Any(gap => Line(piece, 2 * gap, 0) >= least || Line(piece, 0, 2 * gap) >= least)) / (float)pieces.Count;

        int Line((int X, int Z) from, int stepX, int stepZ) => 1 + Along(from, stepX, stepZ) + Along(from, -stepX, -stepZ);

        int Along((int X, int Z) from, int stepX, int stepZ)
        {
            int count = 0;
            while (pieces.Contains((from.X + ((count + 1) * stepX), from.Z + ((count + 1) * stepZ))))
            {
                count++;
            }

            return count;
        }
    }

    /// <summary>The corners of the grid somebody walks to from <paramref name="from"/>, straight or across, with half a metre between their middle and every piece and wall, and round every Deposit and every place the Map keeps free, as a house may come to stand there.</summary>
    public static bool[] Walked(GeneratedMap map, MapGenerationRules rules, Vector3 from)
    {
        MapTerrain terrain = map.Terrain;
        int cornersX = terrain.CellsX + 1;
        bool[] blocked = new bool[cornersX * (terrain.CellsZ + 1)];
        IEnumerable<(Vector3 At, Vector2 Size, float Room)> standing =
        [
            .. map.Clusters.SelectMany(cluster => cluster.Deposits).Select(deposit => (deposit, rules.DepositFootprint, 0f)),
            .. map.Fill!.Pieces.Select(piece => (piece, rules.Fill!.Footprint, 0.5f)),
            .. map.Reserved.Select(place => (place.Position, place.Size, 0f)),
        ];
        foreach ((Vector3 at, Vector2 size, float room) in standing)
        {
            Vector2 reach = (size * 0.5f) + new Vector2(room - 0.001f);
            Vector2 middle = new(at.X - terrain.Origin.X, at.Z - terrain.Origin.Y);
            for (int z = System.Math.Max(0, (int)System.MathF.Ceiling(middle.Y - reach.Y)); z <= System.Math.Min(terrain.CellsZ, middle.Y + reach.Y); z++)
            {
                for (int x = System.Math.Max(0, (int)System.MathF.Ceiling(middle.X - reach.X)); x <= System.Math.Min(terrain.CellsX, middle.X + reach.X); x++)
                {
                    blocked[(z * cornersX) + x] = true;
                }
            }
        }

        bool[] walked = new bool[cornersX * (terrain.CellsZ + 1)];
        Stack<int> left = new([CornerOf(terrain, from)]);
        while (left.TryPop(out int corner))
        {
            if (walked[corner] || !IsFree(corner))
            {
                continue;
            }

            walked[corner] = true;
            left.Push(corner - 1);
            left.Push(corner + 1);
            left.Push(corner - cornersX);
            left.Push(corner + cornersX);
            left.Push(corner - cornersX - 1);
            left.Push(corner - cornersX + 1);
            left.Push(corner + cornersX - 1);
            left.Push(corner + cornersX + 1);
        }

        return walked;

        bool IsFree(int corner)
        {
            int x = corner % cornersX;
            int z = corner / cornersX;
            if (blocked[corner] || x == 0 || z == 0 || x == terrain.CellsX || z == terrain.CellsZ)
            {
                return false;
            }

            int[] round = [terrain.Index(x - 1, z - 1), terrain.Index(x, z - 1), terrain.Index(x - 1, z), terrain.Index(x, z)];
            return round.All(cell => terrain.IsWalkable(cell)) && terrain.CanStep(round[0], round[1]) && terrain.CanStep(round[0], round[2]) && terrain.CanStep(round[1], round[3]) && terrain.CanStep(round[2], round[3]);
        }
    }

    public static bool IsWalkedNear(MapTerrain terrain, bool[] walked, Vector3 at, float reach)
    {
        int corner = CornerOf(terrain, at);
        int cells = (int)reach + 1;
        for (int dz = -cells; dz <= cells; dz++)
        {
            for (int dx = -cells; dx <= cells; dx++)
            {
                int near = corner + (dz * (terrain.CellsX + 1)) + dx;
                if (near >= 0 && near < walked.Length && walked[near] && (dx * dx) + (dz * dz) <= (reach + 0.75f) * (reach + 0.75f))
                {
                    return true;
                }
            }
        }

        return false;
    }

    /// <summary>The walkable cells within <paramref name="radius"/> of <paramref name="at"/>, in a straight line, under no piece.</summary>
    public static int FreeCells(GeneratedMap map, Vector3 at, float radius) => Enumerable.Range(0, map.Terrain.CellCount).Count(cell =>
        map.Terrain.IsWalkable(cell) && Flat(map.Terrain.CellCenter(cell), at) <= radius
        && !map.Fill!.Pieces.Any(piece => System.MathF.Abs(piece.X - map.Terrain.CellCenter(cell).X) < 1.5f && System.MathF.Abs(piece.Z - map.Terrain.CellCenter(cell).Z) < 1.5f));

    /// <summary>How many pieces of <paramref name="size"/> metres stand side by side at one distance from an edge of a square Map, with nothing between them and it.</summary>
    public static int LongestRowAtAnEdge(GeneratedMap map, float size)
    {
        Vector2 half = map.Size * 0.5f;
        IEnumerable<(float Off, float Along)>[] edges =
        [
            map.Fill!.Pieces.Select(piece => (piece.X + half.X, piece.Z)),
            map.Fill.Pieces.Select(piece => (half.X - piece.X, piece.Z)),
            map.Fill.Pieces.Select(piece => (piece.Z + half.Y, piece.X)),
            map.Fill.Pieces.Select(piece => (half.Y - piece.Z, piece.X)),
        ];
        int longest = 0;
        foreach (IGrouping<float, (float Off, float Along)> line in edges.SelectMany(edge => edge.Where(piece => piece.Off < size + 2f).GroupBy(piece => piece.Off)))
        {
            float last = float.NegativeInfinity;
            int row = 0;
            foreach (float along in line.Select(piece => piece.Along).Order())
            {
                row = along - last <= size ? row + 1 : 1;
                last = along;
                longest = System.Math.Max(longest, row);
            }
        }

        return longest;
    }

    private static float Flat(Vector3 a, Vector3 b) => Vector2.Distance(new Vector2(a.X, a.Z), new Vector2(b.X, b.Z));

    private static int CornerOf(MapTerrain terrain, Vector3 at) =>
        ((int)System.MathF.Round(at.Z - terrain.Origin.Y) * (terrain.CellsX + 1)) + (int)System.MathF.Round(at.X - terrain.Origin.X);
}
