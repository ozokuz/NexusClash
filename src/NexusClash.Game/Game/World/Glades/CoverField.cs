using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using NexusClash.Simulation.Glades;

namespace NexusClash.World.Glades;

/// <summary>The Cover of one Glade: a few looks of one cell (<see cref="NexusClash.Glades.GladeCoverDefinition.Look"/>), each drawn at once for all its cells.</summary>
public sealed partial class CoverField : Node3D
{
    private const string Rest = "Rest";

    /// <summary>One cell in so many looks like this, in a Cover that has it.</summary>
    private const string Spire = "Spire";
    private const int CellsToSpire = 9;
    private static readonly string[] _variants = ["A", "B", "C"];

    private readonly List<(string Variant, Transform3D Offset, MultiMesh Cells)> _parts = [];

    /// <summary>How many cells still have their Cover in what is drawn.</summary>
    public int Standing { get; private set; }

    /// <summary>Takes the meshes out of <paramref name="look"/>.</summary>
    public void Begin(PackedScene look)
    {
        ArgumentNullException.ThrowIfNull(look);
        Node scene = look.Instantiate();
        foreach (string variant in _variants.Append(Rest).Append(Spire))
        {
            if (scene.GetNodeOrNull<Node3D>(variant) is not Node3D root)
            {
                continue;
            }

            foreach (MeshInstance3D mesh in root.FindChildren("*", nameof(MeshInstance3D), recursive: true, owned: false).OfType<MeshInstance3D>())
            {
                var cells = new MultiMesh { TransformFormat = MultiMesh.TransformFormatEnum.Transform3D, Mesh = mesh.Mesh };
                _parts.Add((variant, Within(root, mesh), cells));
                AddChild(new MultiMeshInstance3D { Multimesh = cells, Name = $"{variant}{_parts.Count}" });
            }
        }

        scene.Free();
    }

    /// <summary>Draws <paramref name="screen"/>, with what is left of the cells in <paramref name="gone"/>.</summary>
    /// <param name="others">Cells on which something else stands, such as a gate.</param>
    public void Show(CoverScreen screen, IReadOnlyCollection<int> gone, IReadOnlyCollection<int> others)
    {
        ArgumentNullException.ThrowIfNull(screen);
        ArgumentNullException.ThrowIfNull(gone);
        int[] standing = [.. Enumerable.Range(0, screen.Count).Where(cell => screen[cell] && !others.Contains(cell))];
        bool hasSpires = _parts.Exists(part => part.Variant == Spire);
        Standing = standing.Length;
        foreach ((string variant, Transform3D offset, MultiMesh cells) in _parts)
        {
            int[] drawn = [.. variant == Rest ? gone.Except(others) : standing.Where(cell => LookOf(screen, cell, hasSpires) == variant)];
            cells.InstanceCount = drawn.Length;
            for (int i = 0; i < drawn.Length; i++)
            {
                cells.SetInstanceTransform(i, PlaceOf(screen, drawn[i]) * offset);
            }
        }
    }

    private static string LookOf(CoverScreen screen, int cell, bool hasSpires) =>
        hasSpires && MixOf(screen, cell) / 128 % CellsToSpire == 0 ? Spire : _variants[MixOf(screen, cell) % _variants.Length];

    /// <summary>Turned and sized a little otherwise than its neighbours, and always the same for one cell.</summary>
    private Transform3D PlaceOf(CoverScreen screen, int cell)
    {
        int mix = MixOf(screen, cell);
        float size = 0.92f + (mix / 16 % 8 * 0.03f);
        return new Transform3D(new Basis(Vector3.Up, mix / 4 % 4 * Mathf.Pi / 2f).Scaled(new Vector3(size, size, size)), screen.CenterOf(cell).ToGodot() - GlobalPosition);
    }

    private static int MixOf(CoverScreen screen, int cell)
    {
        uint mix = (uint)(((cell + 1) * 73856093) ^ ((int)screen.Position.X * 19349663) ^ ((int)screen.Position.Z * 83492791));
        mix ^= mix >> 13;
        return (int)((mix * 1274126177u) >> 8);
    }

    private static Transform3D Within(Node3D root, Node3D part)
    {
        Transform3D offset = Transform3D.Identity;
        for (Node3D? at = part; at != null && at != root; at = at.GetParent() as Node3D)
        {
            offset = at.Transform * offset;
        }

        return offset;
    }
}
