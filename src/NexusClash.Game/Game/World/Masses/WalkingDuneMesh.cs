using System;
using System.Collections.Generic;
using Godot;
using NexusClash.World.Land;

namespace NexusClash.World.Masses;

/// <summary>A crescent of sand on open ground, as the dunes of a fill are (<see cref="MassLook.IsDune"/>): a long rise, a steep side in the lee of <see cref="MassMesh.Wind"/>, and horns that run ahead with it. Its colours are in its corners.</summary>
[Tool]
[GlobalClass]
public sealed partial class WalkingDuneMesh : PrimitiveMesh
{
    private const float Step = 0.42f;
    private const int Seed = 91;

    private MassLook? _look;

    /// <summary>The look of the other dunes, for its colours.</summary>
    [Export]
    public MassLook? Look
    {
        get => _look;
        set
        {
            _look = value;
            RequestUpdate();
        }
    }

    /// <summary>How long it is along the wind without its horns, how wide across it, and how high, in metres.</summary>
    [Export] public float Length { get; set; } = 5.6f;
    [Export] public float Width { get; set; } = 7.2f;
    [Export] public float Height { get; set; } = 2.4f;

    public override Godot.Collections.Array _CreateMeshArray()
    {
        List<Vector3> corners = [];
        List<Vector3> normals = [];
        List<Color> colours = [];
        int reach = (int)(Mathf.Max(Length, Width) * 1.1f / Step) + 2;
        for (int z = -reach; z < reach; z++)
        {
            for (int x = -reach; x < reach; x++)
            {
                (Vector3 a, Vector3 b, Vector3 c, Vector3 d) = (At(x, z), At(x + 1, z), At(x + 1, z + 1), At(x, z + 1));
                if (Mathf.Abs(a.Y - c.Y) < Mathf.Abs(b.Y - d.Y))
                {
                    Add(a, b, c, x * 2, z);
                    Add(a, c, d, (x * 2) + 1, z);
                }
                else
                {
                    Add(a, b, d, x * 2, z);
                    Add(b, c, d, (x * 2) + 1, z);
                }
            }
        }

        int[] order = new int[corners.Count];
        for (int i = 0; i < order.Length; i++)
        {
            order[i] = i;
        }

        Godot.Collections.Array arrays = [];
        arrays.Resize((int)ArrayType.Max);
        arrays[(int)ArrayType.Vertex] = corners.ToArray();
        arrays[(int)ArrayType.Normal] = normals.ToArray();
        arrays[(int)ArrayType.Color] = colours.ToArray();
        arrays[(int)ArrayType.Index] = order;
        return arrays;

        void Add(Vector3 a, Vector3 b, Vector3 c, int numberX, int numberZ)
        {
            if (Mathf.Max(a.Y, Mathf.Max(b.Y, c.Y)) <= 0f)
            {
                return;
            }

            Vector3 normal = Facets.NormalOf(a, b, c);
            Color colour = Look == null ? Colors.White : MassMesh.SandOf(Look, normal, LandNoise.Hash(numberX, numberZ, Seed + 3));
            foreach (Vector3 corner in (ReadOnlySpan<Vector3>)[a, b, c])
            {
                corners.Add(corner);
                normals.Add(normal);
                colours.Add(colour);
            }
        }
    }

    private Vector3 At(int x, int z)
    {
        Vector2 at = new((x + ((LandNoise.Hash(x, z, Seed) - 0.5f) * 0.5f)) * Step, (z + ((LandNoise.Hash(x, z, Seed + 1) - 0.5f) * 0.5f)) * Step);
        return new Vector3(at.X, Mathf.Max(-0.08f, HeightAt(at)), at.Y);
    }

    /// <summary>How high the sand lies at a place from its middle; below 0 beside it.</summary>
    private float HeightAt(Vector2 at)
    {
        Vector2 wind = MassMesh.Wind;
        float wobble = 0.22f * LandNoise.Smooth(at.X / 1.9f, at.Y / 1.9f, Seed + 2);
        float side = Mathf.Abs(at.Dot(new Vector2(-wind.Y, wind.X)) / (Width * 0.5f)) + (wobble * 0.55f);
        if (side >= 1f)
        {
            return -1f;
        }

        float low = 1f - (side * side);
        float tall = Height * low;
        float fromCrest = at.Dot(wind) - (side * side * Length * 0.5f) + (wobble * 1.5f) - (Length * 0.07f);
        float back = Length * 0.72f * (0.35f + (0.65f * low));
        float front = tall * 1.35f;
        return fromCrest < 0f
            ? fromCrest < -back ? -1f : tall * (1f - Mathf.Pow(-fromCrest / back, 1.7f))
            : fromCrest > front ? -1f : tall * (1f - (fromCrest / front));
    }
}
