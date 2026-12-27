using Godot;

namespace NexusClash.World.Land;

/// <summary>Numbers that look random but follow from a place and a seed alone, so that the land is the same whoever draws it and in whatever order.</summary>
internal static class LandNoise
{
    /// <summary>In [0, 1).</summary>
    public static float Hash(int x, int z, int seed)
    {
        unchecked
        {
            uint h = ((uint)x * 0x8DA6B343u) ^ ((uint)z * 0xD8163841u) ^ ((uint)seed * 0xCB1AB31Fu);
            h ^= h >> 15;
            h *= 0x2C1B3C6Du;
            h ^= h >> 12;
            h *= 0x297A2D39u;
            h ^= h >> 15;
            return (h >> 8) * (1f / (1 << 24));
        }
    }

    /// <summary>A seed of its own for <paramref name="name"/>, the same on every machine.</summary>
    public static int Salt(int seed, string name)
    {
        unchecked
        {
            uint h = 2166136261u ^ (uint)seed;
            foreach (char letter in name)
            {
                h = (h ^ letter) * 16777619u;
            }

            return (int)h;
        }
    }

    /// <summary>Smooth hills between -1 and 1, one to each unit.</summary>
    public static float Smooth(float x, float z, int seed)
    {
        int cellX = Mathf.FloorToInt(x);
        int cellZ = Mathf.FloorToInt(z);
        float u = x - cellX;
        float v = z - cellZ;
        u = u * u * (3f - (2f * u));
        v = v * v * (3f - (2f * v));
        float near = Mathf.Lerp(Hash(cellX, cellZ, seed), Hash(cellX + 1, cellZ, seed), u);
        float far = Mathf.Lerp(Hash(cellX, cellZ + 1, seed), Hash(cellX + 1, cellZ + 1, seed), u);
        return (Mathf.Lerp(near, far, v) * 2f) - 1f;
    }

    /// <summary>Hills with smaller ones on them, between about -1 and 1.</summary>
    public static float Hills(float x, float z, int seed) =>
        (Smooth(x, z, seed) * 0.6f) + (Smooth((x * 2.1f) + 11.3f, (z * 2.1f) - 4.7f, seed + 1) * 0.28f) + (Smooth((x * 4.3f) - 7.1f, (z * 4.3f) + 3.9f, seed + 2) * 0.12f);

    /// <summary>Crests between 0 and 1.</summary>
    public static float Crests(float x, float z, int seed)
    {
        float crest = 1f - Mathf.Abs(Smooth(x, z, seed) * 1.25f);
        float small = 1f - Mathf.Abs(Smooth((x * 2.3f) + 5.1f, (z * 2.3f) + 9.7f, seed + 1) * 1.25f);
        return Mathf.Clamp((crest * 0.68f) + (small * 0.32f), 0f, 1f);
    }
}
