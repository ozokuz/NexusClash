using System;
using Godot;
using NexusClash.World.Land;

namespace NexusClash.World.Masses;

/// <summary>The facets of drifts (<see cref="DriftField"/>), for a <see cref="MassLook"/> that has them in place of columns.</summary>
internal sealed partial class MassMesh
{
    /// <summary>How much of its height a drift has left where somebody dug beside it, at least, and how much more here and there.</summary>
    private const float LeastLeft = 0.5f;
    private const float MoreLeft = 0.35f;

    /// <summary>Where the wind blows to that made the dunes: away from the light, so that their steep sides lie in the shade.</summary>
    public static readonly Vector2 Wind = new Vector2(0.866f, -0.5f).Normalized();

    /// <summary>The colour of sand that faces along <paramref name="normal"/>: that of its lee behind the crest, and everywhere else that of its top.</summary>
    public static Color SandOf(MassLook look, Vector3 normal, float luck) =>
        Shade(look.Top.Lerp(look.Side, Mathf.SmoothStep(0.12f, 0.5f, new Vector2(normal.X, normal.Z).Dot(Wind))), (luck - 0.5f) * 0.018f);

    /// <summary>Adds the cell of a drift: eight facets, and a wall where the ground drops or somebody dug.</summary>
    private void AddDrift(DriftField drift, int x, int z, ReadOnlySpan<Neighbour> beside, float lift)
    {
        int cell = _columns.CellOf(x, z);
        float ground = _columns.GroundAt(cell);
        _left = 1f - BeyondFade(x, z);
        Span<Vector3> corners = stackalloc Vector3[9];
        for (int i = 0; i < corners.Length; i++)
        {
            corners[i] = CornerOf(drift, (x * 2) + (i % 3), (z * 2) + (i / 3), ground, lift);
        }

        for (int part = 0; part < 4; part++)
        {
            (int cornerX, int cornerZ) = ((x * 2) + (part & 1), (z * 2) + (part >> 1));
            int first = (part & 1) + (3 * (part >> 1));
            (Vector3 a, Vector3 b, Vector3 c, Vector3 d) = (corners[first], corners[first + 1], corners[first + 4], corners[first + 3]);
            if (((cornerX + cornerZ) & 1) == 0)
            {
                DriftFacet(a, b, c, cornerX * 2, cornerZ);
                DriftFacet(a, c, d, (cornerX * 2) + 1, cornerZ);
            }
            else
            {
                DriftFacet(a, b, d, cornerX * 2, cornerZ);
                DriftFacet(b, c, d, (cornerX * 2) + 1, cornerZ);
            }
        }

        int shift = z & 1;
        AddWall(beside[0], _columns.CellOf(x + 1, z), ground, corners[8], corners[5], corners[2]);
        AddWall(beside[3], _columns.CellOf(x - 1, z), ground, corners[0], corners[3], corners[6]);
        AddWall(beside[1 + shift], _columns.CellOf(x, z + 1), ground, corners[6], corners[7], corners[8]);
        AddWall(beside[5 - shift], _columns.CellOf(x, z - 1), ground, corners[2], corners[1], corners[0]);
    }

    /// <summary>A corner of a drift as it stands now: lower and a little further back where a cell beside it was dug out.</summary>
    private Vector3 CornerOf(DriftField drift, int cornerX, int cornerZ, float ground, float lift)
    {
        Vector2 place = drift.PlaceOf(cornerX, cornerZ);
        float height = drift.HeightAt(cornerX, cornerZ);
        if (height > 0f)
        {
            (int fromX, int fromZ) = (Mathf.FloorToInt((cornerX - 1) * 0.5f), Mathf.FloorToInt((cornerZ - 1) * 0.5f));
            Vector2 back = Vector2.Zero;
            bool isDug = false;
            for (int cellZ = fromZ; cellZ <= cornerZ >> 1; cellZ++)
            {
                for (int cellX = fromX; cellX <= cornerX >> 1; cellX++)
                {
                    if (!_isStanding(cellX, cellZ))
                    {
                        isDug |= _columns.IsOwn(cellX, cellZ);
                        back -= new Vector2(cellX + 0.5f - (cornerX * 0.5f), cellZ + 0.5f - (cornerZ * 0.5f));
                    }
                }
            }

            if (isDug)
            {
                float luck = LandNoise.Hash(cornerX, cornerZ, 68);
                height *= LeastLeft + (MoreLeft * luck);
                place += back.Normalized() * (0.28f * LandNoise.Hash(cornerX, cornerZ, 69));
            }
        }

        return new Vector3(place.X, ground + height + lift, place.Y);
    }

    /// <summary>What shows between a drift or heap and lower ground or a hole beside it.</summary>
    private void AddWall(Neighbour next, int nextCell, float ground, Vector3 a, Vector3 b, Vector3 c)
    {
        float below = _columns.GroundAt(nextCell);
        if (next == Neighbour.Standing && below >= ground - 0.01f)
        {
            return;
        }

        float foot = next == Neighbour.Standing ? below - Footing : Mathf.Min(ground, below) - 0.1f;
        Color colour = next == Neighbour.Broken ? _look.Fresh : _look.Side;
        for (int i = 0; i < 2; i++)
        {
            (Vector3 near, Vector3 far) = i == 0 ? (a, b) : (b, c);
            if (near.Y < foot + 0.2f && far.Y < foot + 0.2f)
            {
                continue;
            }

            (Vector3 footNear, Vector3 footFar) = (near with { Y = foot }, far with { Y = foot });
            Facet(footNear, far, footFar, colour, default);
            Facet(footNear, near, far, Shade(colour, 0.03f), default);
            AddShade(footNear, far, footFar);
            AddShade(footNear, near, far);
        }
    }

    private void DriftFacet(Vector3 a, Vector3 b, Vector3 c, int numberX, int numberZ)
    {
        Vector3 normal = Land.Facets.NormalOf(a, b, c);
        float luck = LandNoise.Hash(numberX, numberZ, 65);
        Facet(a, b, c, _look.IsDune ? SandOf(_look, normal, luck) : Shade(_look.Side.Lerp(_look.Top, Mathf.SmoothStep(0.4f, 0.88f, normal.Y)), (luck - 0.5f) * 0.03f), default);
        AddShade(a, b, c);
    }
}
