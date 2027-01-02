using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using NexusClash.Simulation.MapGeneration;
using NexusClash.World.Land;

namespace NexusClash.World.Masses;

/// <summary>The blocks along the edge of a mass (<see cref="MassLook.Blocks"/>), a few further in, and the hulls in heaps (<see cref="MassLook.Hulls"/>). Each square draws those of one kind at once; those of heaps are part of its mesh.</summary>
public sealed partial class MassView
{
    /// <summary>Further in than this a block stands on its own, in metres, one cell in how many tries to have one, and how far apart these are.</summary>
    private const float InnerDepth = 2f;
    private const float InnerChance = 0.02f;
    private const float InnerSpacing = 7f;

    /// <summary>How much of a block that stands further in looks out of the snow, in metres.</summary>
    private const float InnerShown = 1f;

    /// <summary>How deep in a heap the middle of a hull is at least, and how much of it looks out, in metres; one cell in how many tries to have one; and how much further than another hull a block keeps away.</summary>
    private const float HullDepth = 2.4f;
    private const float HullShown = 1.35f;
    private const float HullChance = 0.16f;
    private const float BlockFromHull = 1.7f;

    /// <summary>The meshes of each kind, with their places in its scene: first the blocks, then the hulls.</summary>
    private (Mesh Mesh, Transform3D Offset)[][] _blockKinds = [];

    /// <summary>The facets of each kind, for heaps.</summary>
    private MassMesh.ModelFacet[][] _blockFacets = [];

    /// <summary>A block or hull: its kind, where it stands and the column it goes with.</summary>
    /// <param name="IsWide">True when it goes with the four columns beside that one too.</param>
    private readonly record struct Block(int Kind, Transform3D Place, int X, int Z, bool IsWide = false);

    /// <summary>The cells on which pieces of other fills stand among those of the mass.</summary>
    private static HashSet<int> CellsOfOthers(GeneratedMap map)
    {
        GeneratedFill fill = map.Fill!;
        float half = fill.FootprintCells * MapTerrain.CellSize * 0.5f;
        HashSet<int> cells = [];
        for (int piece = 0; piece < fill.Pieces.Count; piece++)
        {
            if (fill.FillOf(piece) != fill.Fill)
            {
                map.Terrain.CellRange(fill.Pieces[piece], half, half, out int minX, out int maxX, out int minZ, out int maxZ);
                for (int z = Math.Max(0, minZ); z <= Math.Min(map.Terrain.CellsZ - 1, maxZ); z++)
                {
                    for (int x = Math.Max(0, minX); x <= Math.Min(map.Terrain.CellsX - 1, maxX); x++)
                    {
                        cells.Add(map.Terrain.Index(x, z));
                    }
                }
            }
        }

        return cells;
    }

    private void PlaceBlocks()
    {
        _blockKinds = [.. _look.Blocks.Concat(_look.Hulls).Select(MeshesOf)];
        _blockFacets = _look.IsHeap ? [.. _blockKinds.Select(FacetsOf)] : [];
        List<Vector2> hulls = _look.Hulls.Length == 0 ? [] : PlaceHulls();
        if (_look.Blocks.Length == 0)
        {
            return;
        }

        List<Vector2> taken = [];
        for (int z = -MassColumns.Beyond; z < _terrain.CellsZ + MassColumns.Beyond; z++)
        {
            for (int x = -MassColumns.Beyond; x < _terrain.CellsX + MassColumns.Beyond; x++)
            {
                if (_columns.IsOwn(x, z))
                {
                    PlaceBlock(x, z, taken, hulls);
                }
            }
        }
    }

    /// <summary>Lets hulls stick out of the heaps, and returns where.</summary>
    private List<Vector2> PlaceHulls()
    {
        List<Vector2> taken = [];
        for (int cell = 0; cell < _terrain.CellCount; cell++)
        {
            (int x, int z) = (_terrain.XOf(cell), _terrain.ZOf(cell));
            Vector2 at = new(_terrain.Origin.X + x + 0.5f, _terrain.Origin.Y + z + 0.5f);
            float depth = _columns.DepthAt(cell);
            if (!_columns.IsOwn(x, z) || depth <= HullDepth || LandNoise.Hash(x, z, 77) >= HullChance || taken.Exists(other => other.DistanceTo(at) < 2f * _look.HullReach))
            {
                continue;
            }

            taken.Add(at);
            float size = Mathf.Min(depth / 2.6f, 1.2f + (LandNoise.Hash(x, z, 79) * 0.75f));
            Vector3 turn = new((LandNoise.Hash(x, z, 82) - 0.5f) * 0.3f, LandNoise.Hash(x, z, 81) * Mathf.Tau, (LandNoise.Hash(x, z, 83) - 0.5f) * 0.3f);
            float foot = Mathf.Max(_columns.GroundAt(cell), _columns.TopOf(x, z) - HullShown);
            Transform3D place = new(Basis.FromEuler(turn).Scaled(Vector3.One * size), new Vector3(at.X, foot, at.Y));
            int kind = _look.Blocks.Length + (int)(LandNoise.Hash(x, z, 80) * _look.Hulls.Length);
            PartAt(x, z).Blocks.Add(new Block(kind, place, x, z, IsWide: true));
        }

        return taken;
    }

    private void PlaceBlock(int x, int z, List<Vector2> taken, List<Vector2> hulls)
    {
        Vector2 at = new(_terrain.Origin.X + x + 0.5f, _terrain.Origin.Y + z + 0.5f);
        Vector2 inwards = Vector2.Zero;
        foreach (Vector2I way in new Vector2I[] { new(1, 0), new(-1, 0), new(0, 1), new(0, -1) })
        {
            inwards -= _columns.IsOpenGround(x + way.X, z + way.Y) ? way : Vector2.Zero;
        }

        float luck = LandNoise.Hash(x, z, 77);
        bool isEdge = inwards != Vector2.Zero;
        // They stand in rows with bare snow between, not evenly all round.
        bool isWanted = isEdge ? luck < 0.8f && (LandNoise.Hills(at.X / 9f, at.Y / 9f, 91) * 0.9f) + 0.5f < _look.BlockShare
            : luck < InnerChance && !_look.IsHeap && !_columns.IsBeyond(x, z) && _columns.DepthAt(_columns.CellOf(x, z)) > InnerDepth;
        float apart = isEdge ? _look.BlockSpacing : InnerSpacing;
        if (!isWanted || taken.Exists(other => other.DistanceTo(at) < apart) || hulls.Exists(other => other.DistanceTo(at) < BlockFromHull * _look.HullReach))
        {
            return;
        }

        taken.Add(at);
        int cell = _columns.CellOf(x, z);
        float turn = (LandNoise.Hash(x, z, 78) - 0.5f) * 1.1f;
        float yaw = isEdge ? Mathf.Atan2(-inwards.X, -inwards.Y) + turn : turn * 6f;
        float size = (isEdge ? 0.75f : 0.85f) + (LandNoise.Hash(x, z, 79) * 0.45f);
        size *= _look.BlockSize;
        size *= 1f - Mathf.Min(0.5f, _columns.DistanceOf(x, z) * 0.08f);
        Vector2 spot = at + (inwards.Normalized() * 0.35f * _look.BlockSize);
        float foot = isEdge ? _columns.GroundAt(cell) - 0.1f : _columns.TopOf(x, z) - InnerShown;
        Transform3D place = new(new Basis(Vector3.Up, yaw).Scaled(Vector3.One * size), new Vector3(spot.X, foot, spot.Y));
        int kind = (int)(LandNoise.Hash(x, z, 80) * _look.Blocks.Length);
        PartAt(x, z).Blocks.Add(new Block(kind, place, x, z));
    }

    private bool IsStanding(Block block) => IsStanding(block.X, block.Z)
        && (!block.IsWide || (IsStanding(block.X - 1, block.Z) && IsStanding(block.X + 1, block.Z) && IsStanding(block.X, block.Z - 1) && IsStanding(block.X, block.Z + 1)));

    private Part PartAt(int x, int z) => _parts[(PartOf(Math.Clamp(z, 0, _terrain.CellsZ - 1)) * _partsX) + PartOf(Math.Clamp(x, 0, _terrain.CellsX - 1))];

    private void ShowBlocks(Part part)
    {
        foreach (IGrouping<int, Block> kind in part.Blocks.GroupBy(block => block.Kind))
        {
            Block[] standing = [.. kind.Where(IsStanding)];
            for (int i = 0; i < _blockKinds[kind.Key].Length; i++)
            {
                (Mesh mesh, Transform3D offset) = _blockKinds[kind.Key][i];
                if (!part.BlockMeshes.TryGetValue((kind.Key, i), out MultiMesh? drawn))
                {
                    part.BlockMeshes[(kind.Key, i)] = drawn = new MultiMesh { TransformFormat = MultiMesh.TransformFormatEnum.Transform3D, Mesh = mesh };
                    AddChild(new MultiMeshInstance3D { Multimesh = drawn });
                }

                drawn.InstanceCount = standing.Length;
                for (int j = 0; j < standing.Length; j++)
                {
                    drawn.SetInstanceTransform(j, standing[j].Place * offset);
                }
            }
        }
    }

    private static MassMesh.ModelFacet[] FacetsOf((Mesh Mesh, Transform3D Offset)[] meshes)
    {
        List<MassMesh.ModelFacet> facets = [];
        foreach ((Mesh mesh, Transform3D offset) in meshes)
        {
            for (int surface = 0; surface < mesh.GetSurfaceCount(); surface++)
            {
                Color colour = mesh.SurfaceGetMaterial(surface) is BaseMaterial3D material ? material.AlbedoColor : Colors.White;
                using Godot.Collections.Array arrays = mesh.SurfaceGetArrays(surface);
                Vector3[] corners = arrays[(int)Mesh.ArrayType.Vertex].AsVector3Array();
                int[] order = arrays[(int)Mesh.ArrayType.Index].AsInt32Array();
                order = order.Length > 0 ? order : [.. Enumerable.Range(0, corners.Length)];
                for (int i = 0; i < order.Length; i += 3)
                {
                    facets.Add(new MassMesh.ModelFacet(offset * corners[order[i]], offset * corners[order[i + 1]], offset * corners[order[i + 2]], colour));
                }
            }
        }

        return [.. facets];
    }

    private static (Mesh Mesh, Transform3D Offset)[] MeshesOf(PackedScene scene)
    {
        Node3D root = scene.Instantiate<Node3D>();
        List<(Mesh, Transform3D)> meshes = [];
        foreach (MeshInstance3D part in root.FindChildren("*", nameof(MeshInstance3D), owned: false).OfType<MeshInstance3D>().Concat(root is MeshInstance3D own ? [own] : []))
        {
            Transform3D offset = Transform3D.Identity;
            for (Node3D? at = part; at != null && at != root; at = at.GetParent() as Node3D)
            {
                offset = at.Transform * offset;
            }

            meshes.Add((part.Mesh, offset));
        }

        root.Free();
        return [.. meshes];
    }
}
