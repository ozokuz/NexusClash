using System.Collections.Generic;
using Godot;
using NexusClash.Match;
using NexusClash.Simulation.MapGeneration;
using NexusClash.World.Environments;

namespace NexusClash.World;

/// <summary>Draws the frozen water of the match's Map as one flat layer just over the ground. It is there from the start, as the ground is.</summary>
public sealed partial class FrozenWaterView : MeshInstance3D
{
    [Export] private MatchController? _matchController;

    /// <summary>How far over the ground it lies, in metres.</summary>
    [Export] private float _lift = 0.03f;

    private MapTerrain? _drawn;

    /// <summary>How many cells it shows.</summary>
    public int Cells { get; private set; }

    public override void _EnterTree()
    {
        if (_matchController != null)
        {
            _matchController.ViewUpdated += Draw;
        }
    }

    public override void _ExitTree()
    {
        if (_matchController != null)
        {
            _matchController.ViewUpdated -= Draw;
        }
    }

    private void Draw(Simulation.Views.MatchView view)
    {
        MapTerrain? terrain = _matchController!.Map?.Terrain;
        if (ReferenceEquals(terrain, _drawn))
        {
            return;
        }

        _drawn = terrain;
        FrozenWaterDefinition? water = _matchController.Config.PlayedEnvironment.Water;
        MaterialOverride = water?.Look;
        Mesh = water != null && terrain is { HasWater: true } ? MeshOf(terrain) : null;
        Cells = Mesh == null ? 0 : Cells;
    }

    private ArrayMesh MeshOf(MapTerrain terrain)
    {
        List<Vector3> corners = [];
        List<Vector3> normals = [];
        List<int> triangles = [];
        Cells = 0;
        for (int cell = 0; cell < terrain.CellCount; cell++)
        {
            if (!terrain.IsWater(cell))
            {
                continue;
            }

            // No pond crosses a Cliff, so a cell is as level as its middle.
            Cells++;
            Vector3 middle = terrain.CellCenter(cell).ToGodot() + (Vector3.Up * _lift);
            int first = corners.Count;
            const float half = MapTerrain.CellSize * 0.5f;
            corners.AddRange([middle + new Vector3(-half, 0f, -half), middle + new Vector3(half, 0f, -half), middle + new Vector3(half, 0f, half), middle + new Vector3(-half, 0f, half)]);
            normals.AddRange([Vector3.Up, Vector3.Up, Vector3.Up, Vector3.Up]);
            triangles.AddRange([first, first + 1, first + 2, first, first + 2, first + 3]);
        }

        Godot.Collections.Array arrays = [];
        arrays.Resize((int)Mesh.ArrayType.Max);
        arrays[(int)Mesh.ArrayType.Vertex] = corners.ToArray();
        arrays[(int)Mesh.ArrayType.Normal] = normals.ToArray();
        arrays[(int)Mesh.ArrayType.Index] = triangles.ToArray();
        ArrayMesh mesh = new();
        mesh.AddSurfaceFromArrays(Mesh.PrimitiveType.Triangles, arrays);
        return mesh;
    }
}
