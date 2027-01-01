using System;
using Godot;
using NexusClash.World.Environments;

namespace NexusClash.World.Land;

/// <summary>Which of its colours each facet of a <see cref="LandLook"/> has.</summary>
internal sealed class LandPalette(LandLook look, int seed)
{
    /// <summary>Between which of <paramref name="colours"/>, from dark to light, a facet is, as the patches at <paramref name="place"/> have it. They run into each other without steps.</summary>
    public Color Pick(Color[] colours, Vector2 place, (int X, int Z) number, float patches)
    {
        float hills = LandNoise.Hills(place.X * patches / look.PatchSize, place.Y * patches / look.PatchSize, seed + 41);
        float at = 0.5f + (hills * 0.75f) + ((LandNoise.Hash(number.X, number.Z, seed + 42) - 0.5f) * look.Scatter);
        float along = Mathf.Clamp(at, 0f, 1f) * (colours.Length - 1);
        int before = Math.Max(0, Math.Min((int)along, colours.Length - 2));
        Color colour = colours[before].Lerp(colours[Math.Min(before + 1, colours.Length - 1)], along - before);
        float shade = 1f + ((LandNoise.Hash(number.X, number.Z, seed + 43) - 0.5f) * 2f * look.FacetContrast);
        return colour.Shaded(shade);
    }
}
