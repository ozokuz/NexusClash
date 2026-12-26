using System.Collections.Generic;
using System.Numerics;
using NexusClash.Simulation.MapGeneration;

namespace NexusClash.Simulation.Navigation;

/// <summary>The walkable ground as Recast takes it.</summary>
public sealed partial class DotRecastPathfinder
{
    /// <summary>
    /// Vertices and triangle indices for Recast. Each quad's triangles are wound so their normal
    /// points up by Recast's rule (edge AB x edge AC).
    /// </summary>
    private static (float[] Vertices, int[] Faces) Triangles(IReadOnlyList<GroundQuad> quads)
    {
        float[] vertices = new float[quads.Count * 4 * 3];
        int[] faces = new int[quads.Count * 6];
        for (int q = 0; q < quads.Count; q++)
        {
            GroundQuad quad = quads[q];
            int v = q * 4;
            Put(vertices, v, quad.A);
            Put(vertices, v + 1, quad.B);
            Put(vertices, v + 2, quad.C);
            Put(vertices, v + 3, quad.D);
            int f = q * 6;
            faces[f] = v;
            faces[f + 1] = v + 2;
            faces[f + 2] = v + 1;
            faces[f + 3] = v;
            faces[f + 4] = v + 3;
            faces[f + 5] = v + 2;
        }

        return (vertices, faces);
    }

    private static void Put(float[] vertices, int vertex, Vector3 position)
    {
        vertices[vertex * 3] = position.X;
        vertices[vertex * 3 + 1] = position.Y;
        vertices[vertex * 3 + 2] = position.Z;
    }
}
