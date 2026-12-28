using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using NexusClash.Simulation.Cover;
using NexusClash.Simulation.MapGeneration;
using NexusClash.World.Land;

namespace NexusClash.World.Cover;

/// <summary>Draws some cells of one metre on the ground as one area with a line round it, whatever kind of cover it is for.</summary>
public sealed partial class CoverGround : MeshInstance3D
{
    /// <summary>How far inside its cell a corner's height is taken, as the ground may jump at the edge.</summary>
    private const float Inset = 0.02f;

    /// <summary>How far over the ground it is drawn.</summary>
    [Export] private float _lift = 0.06f;

    /// <summary>Presses down what grows under it.</summary>
    [Export] private GroundMark _mark = null!;

    private readonly HashSet<int> _cells = [];

    /// <summary>The cells drawn now, as <see cref="CoverMap"/> counts them.</summary>
    public IReadOnlySet<int> Cells => _cells;

    /// <summary>Draws <paramref name="cells"/> of <paramref name="map"/> on <paramref name="terrain"/>; none hides it.</summary>
    /// <param name="isOutside">Which cells beside them the area ends at with a line; null for all that aren't drawn.</param>
    public void Draw(IEnumerable<int> cells, CoverMap map, MapTerrain? terrain, Func<int, bool>? isOutside = null)
    {
        _cells.Clear();
        _cells.UnionWith(cells);
        Visible = _cells.Count > 0;
        Mesh = null;
        if (_cells.Count == 0)
        {
            return;
        }

        int all = map.CellsX * map.CellsZ;
        float EndsAt(int neighbour) => _cells.Contains(neighbour) || (neighbour >= 0 && neighbour < all && isOutside?.Invoke(neighbour) == false) ? 0f : 1f;
        List<Vector3> corners = [];
        List<Vector2> uvs = [];
        List<Color> edges = [];
        List<int> triangles = [];
        foreach (int cell in _cells)
        {
            int x = cell % map.CellsX;
            Vector3 middle = map.CenterOf(cell).ToGodot();
            var edge = new Color(EndsAt(cell - map.CellsX), EndsAt(x + 1 < map.CellsX ? cell + 1 : -1), EndsAt(cell + map.CellsX), EndsAt(x > 0 ? cell - 1 : -1));
            int first = corners.Count;
            for (int corner = 0; corner < 4; corner++)
            {
                Vector2 uv = new(corner is 1 or 2 ? 1f : 0f, corner is 2 or 3 ? 1f : 0f);
                Vector3 side = new(uv.X - 0.5f, 0f, uv.Y - 0.5f);
                float height = terrain?.HeightAt((middle + (side * (1f - (2f * Inset)))).ToNumerics()) ?? 0f;
                corners.Add(middle + side + (Vector3.Up * (height + _lift)));
                uvs.Add(uv);
                edges.Add(edge);
            }

            triangles.AddRange([first, first + 1, first + 2, first, first + 2, first + 3]);
        }

        Godot.Collections.Array arrays = [];
        arrays.Resize((int)Mesh.ArrayType.Max);
        arrays[(int)Mesh.ArrayType.Vertex] = corners.ToArray();
        arrays[(int)Mesh.ArrayType.TexUV] = uvs.ToArray();
        arrays[(int)Mesh.ArrayType.Color] = edges.ToArray();
        arrays[(int)Mesh.ArrayType.Index] = triangles.ToArray();
        var mesh = new ArrayMesh();
        mesh.AddSurfaceFromArrays(Mesh.PrimitiveType.Triangles, arrays);
        Mesh = mesh;
        _mark.Ground = Rows(map);
    }

    /// <summary>The cells as strips along x, which are fewer.</summary>
    private List<TakenGround> Rows(CoverMap map)
    {
        List<TakenGround> rows = [];
        foreach (int first in _cells.Where(cell => cell % map.CellsX == 0 || !_cells.Contains(cell - 1)))
        {
            int length = 1;
            while ((first + length) % map.CellsX != 0 && _cells.Contains(first + length))
            {
                length++;
            }

            Vector3 middle = map.CenterOf(first).ToGodot();
            rows.Add(new TakenGround(new Vector2(middle.X + ((length - 1) * 0.5f), middle.Z), new Vector2(length, 1f)));
        }

        return rows;
    }

    /// <summary>Hides it.</summary>
    public void Clear()
    {
        _cells.Clear();
        Visible = false;
    }
}
