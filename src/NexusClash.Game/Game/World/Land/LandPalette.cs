using System;
using Godot;
using NexusClash.World.Environments;

namespace NexusClash.World.Land;

/// <summary>Which of its colours each facet of a <see cref="LandLook"/> has.</summary>
internal sealed class LandPalette(LandLook look, int seed)
{
    /// <summary>How many steps there are from one colour of the ground to another.</summary>
    private const float Tones = 4f;

    /// <summary>How much of a step the luck of a facet makes.</summary>
    private const float Luck = 0.9f;

    /// <summary>A smaller share of a colour than this is none.</summary>
    private const float Least = 0.04f;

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

    /// <summary>
    /// How much of the colour that begins at a place a whole facet has, where <paramref name="share"/> says how far that has begun: none, all, or one of a few tones between. Near the
    /// next tone each facet takes either by its own luck, so that the tones don't lie in lines. It is never more than one off, so that no facet stands out from those round it.
    /// </summary>
    public float ToneOf(float share, (int X, int Z) number)
    {
        if (share <= Least || share >= 1f - Least)
        {
            return share <= Least ? 0f : 1f;
        }

        float luck = LandNoise.Hash(number.X, number.Z, seed + 11) - 0.5f;
        return Mathf.Clamp(Mathf.Round((share * Tones) + (luck * Luck)) / Tones, 0f, 1f);
    }
}
