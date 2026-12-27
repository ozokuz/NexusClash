using System;
using Godot;
using NexusClash.World.Environments;

namespace NexusClash.World.Land;

/// <summary>Which of its colours each facet of a <see cref="LandLook"/> has.</summary>
internal sealed class LandPalette(LandLook look, int seed)
{
    /// <summary>One of <paramref name="colours"/>, from dark to light, as the patches at <paramref name="place"/> have it.</summary>
    public Color Pick(Color[] colours, Vector2 place, (int X, int Z) number, float patches)
    {
        float hills = LandNoise.Hills(place.X * patches / look.PatchSize, place.Y * patches / look.PatchSize, seed + 41);
        float at = 0.5f + (hills * 0.75f) + ((LandNoise.Hash(number.X, number.Z, seed + 42) - 0.5f) * look.Scatter);
        Color colour = colours[Math.Clamp((int)(at * colours.Length), 0, colours.Length - 1)];
        float shade = 1f + ((LandNoise.Hash(number.X, number.Z, seed + 43) - 0.5f) * 2f * look.FacetContrast);
        return colour.Shaded(shade);
    }
}
