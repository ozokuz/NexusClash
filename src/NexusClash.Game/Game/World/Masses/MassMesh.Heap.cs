using System;
using System.Collections.Generic;
using Godot;
using NexusClash.World.Land;

namespace NexusClash.World.Masses;

/// <summary>
/// The cells of heaps (<see cref="HeapField"/>), for a <see cref="MassLook"/> that has them in place of columns: a slope of fine scrap with a few large plates on it, a ragged foot and loose plates before that.
/// Each belongs to its cell, so it goes when the cell does.
/// </summary>
internal sealed partial class MassMesh
{
    /// <summary>How thick a plate is, and how far its foot runs into the ground.</summary>
    private const float PlateThickness = 0.09f;
    private const float HeapFooting = 0.06f;

    /// <summary>How many strips a large plate bends in.</summary>
    private const int Strips = 3;

    /// <summary>A facet of a model, with the colour of its material.</summary>
    internal readonly record struct ModelFacet(Vector3 A, Vector3 B, Vector3 C, Color Colour);

    /// <summary>A cell of a heap while it is added.</summary>
    /// <param name="Rust">How rusty the scrap is there, from 0 to 1. Whole stretches are, and others are dull steel, as they were different ships.</param>
    /// <param name="Patch">Which of the colours it has, from 0 to 1, alike for a stretch, so that the heaps have large shapes from afar.</param>
    private readonly record struct HeapCell(HeapField Heap, int X, int Z, float Ground, float Lift, Vector2 Middle, float Rust, float Patch)
    {
        public Vector3 Corner(int x, int z)
        {
            Vector2 at = Heap.PlaceOf((X * 2) + x, (Z * 2) + z);
            return new Vector3(at.X, Ground + Heap.HeightAt((X * 2) + x, (Z * 2) + z) + Lift, at.Y);
        }

        public float Luck(int salt) => LandNoise.Hash(X, Z, salt);
    }

    private void AddHeap(HeapField heap, int x, int z, ReadOnlySpan<Neighbour> beside, float lift)
    {
        Vector2 middle = _columns.MiddleOf(x, z);
        float rust = Mathf.SmoothStep(0.12f, 0.42f, LandNoise.Hills(middle.X / 13f, middle.Y / 13f, 111));
        float patch = 0.5f + (LandNoise.Smooth(middle.X / 7f, middle.Y / 7f, 113) * 0.5f);
        HeapCell cell = new(heap, x, z, _columns.GroundAt(_columns.CellOf(x, z)), lift, middle, rust, patch);
        _left = 1f - BeyondFade(x, z);
        for (int part = 0; part < 4; part++)
        {
            (int cornerX, int cornerZ) = (part & 1, part >> 1);
            (Vector3 a, Vector3 c) = (cell.Corner(cornerX, cornerZ), cell.Corner(cornerX + 1, cornerZ + 1));
            AddBed(cell, a, cell.Corner(cornerX + 1, cornerZ), c, part);
            AddBed(cell, a, c, cell.Corner(cornerX, cornerZ + 1), part + 4);
        }

        int shift = z & 1;
        AddSide(cell, beside[0], new Vector2I(1, 0), new Vector2I(2, 2), new Vector2I(2, 0), 0);
        AddSide(cell, beside[3], new Vector2I(-1, 0), new Vector2I(0, 0), new Vector2I(0, 2), 1);
        AddSide(cell, beside[1 + shift], new Vector2I(0, 1), new Vector2I(0, 2), new Vector2I(2, 2), 2);
        AddSide(cell, beside[5 - shift], new Vector2I(0, -1), new Vector2I(2, 0), new Vector2I(0, 0), 3);
        if (lift <= 0f)
        {
            AddPlates(cell);
        }
    }

    /// <summary>Adds a block or hull that stands on column <paramref name="x"/>, <paramref name="z"/>, in the same mesh as the heap, so that it costs no draw of its own.</summary>
    public void AddModel(IEnumerable<ModelFacet> model, Transform3D place, int x, int z)
    {
        _left = 1f - BeyondFade(x, z);
        foreach (ModelFacet facet in model)
        {
            (Vector3 a, Vector3 b, Vector3 c) = (place * facet.A, place * facet.B, place * facet.C);
            Facet(a, b, c, facet.Colour, default);
            AddShade(a, b, c);
        }
    }

    /// <summary>A facet of the fine scrap under the plates.</summary>
    private void AddBed(HeapCell cell, Vector3 a, Vector3 b, Vector3 c, int number)
    {
        Color colour = _look.Side.Lerp(_look.Top, 0.5f + (0.5f * LandNoise.Smooth(cell.Middle.X / 5f, cell.Middle.Y / 5f, 114)));
        colour = _look.Rust.Length > 0 ? colour.Lerp(_look.Rust[0], cell.Rust * 0.55f) : colour;
        Facet(a, b, c, Shade(colour, (LandNoise.Hash((cell.X * 8) + number, cell.Z, 67) - 0.5f) * 0.025f), default);
        AddShade(a, b, c);
    }

    /// <summary>What sticks out of a cell: one large plate, a smaller one or a beam, or nothing.</summary>
    private void AddPlates(HeapCell cell)
    {
        float depth = cell.Heap.DepthAt((cell.X * 2) + 1, (cell.Z * 2) + 1);
        float chance = cell.Luck(120);
        if (chance < 0.36f)
        {
            (Vector3 at, Vector3 up) = Lying(cell, 140, 0.3f);
            float length = Mathf.Min(1.9f + (cell.Luck(170) * 1.9f), 0.85f + (depth * 1.3f));
            float bend = cell.Luck(171) < 0.55f ? 0.12f + (0.2f * cell.Luck(172)) : 0f;
            Vector3 along = Turned(up, cell.Luck(160));
            AddPlate(at + (up * (0.05f + (0.16f * cell.Luck(173)))), along, up, new Vector2(length, length * (0.5f + (cell.Luck(180) * 0.3f))), bend, 0.65f + (0.35f * cell.Luck(181)), PlateColour(cell, 0), length > 1.3f);
        }
        else if (chance < 0.47f)
        {
            (Vector3 at, Vector3 up) = Lying(cell, 141, 0.6f);
            float length = 0.6f + (cell.Luck(174) * 0.5f);
            AddBoard(at + (up * 0.05f), Turned(up, cell.Luck(161)), up, new Vector3(length, length * 0.6f, PlateThickness), PlateColour(cell, 1));
        }
        else if (chance < 0.5f && depth > 1f)
        {
            (Vector3 at, Vector3 up) = Lying(cell, 142, 0f);
            Vector3 along = (up + (Vector3.Right.Rotated(Vector3.Up, cell.Luck(191) * Mathf.Tau) * 1.6f)).Normalized();
            float length = 1.6f + (cell.Luck(192) * 1.4f);
            AddBoard(at + (along * length * 0.28f), along, along.Cross(Vector3.Up).Normalized().Cross(along).Normalized(), new Vector3(length, 0.17f, 0.17f), PlateColour(cell, 7));
        }
    }

    /// <summary>A spot on the slope of a cell and which way is up there, by up to <paramref name="askew"/> out of true.</summary>
    private static (Vector3 At, Vector3 Up) Lying(HeapCell cell, int salt, float askew)
    {
        (Vector3 a, Vector3 b, Vector3 c, Vector3 d) = (cell.Corner(0, 0), cell.Corner(2, 0), cell.Corner(2, 2), cell.Corner(0, 2));
        (float u, float v) = (cell.Luck(121), cell.Luck(122));
        Vector3 up = Upwards((d - b).Cross(c - a)) + (new Vector3(cell.Luck(salt) - 0.5f, 0f, cell.Luck(salt + 10) - 0.5f) * askew);
        return (a.Lerp(b, u).Lerp(d.Lerp(c, u), v), up.Normalized());
    }

    private static Vector3 Upwards(Vector3 normal) => (normal.Y < 0f ? -normal : normal).Normalized();

    /// <summary>A way along a plate that has <paramref name="up"/> over it.</summary>
    private static Vector3 Turned(Vector3 up, float luck) => up.Cross(Vector3.Right.Rotated(Vector3.Up, luck * Mathf.Tau)).Normalized();

    private Color PlateColour(HeapCell cell, int number)
    {
        bool isRusty = cell.Luck(210 + number) < 0.02f + (0.8f * cell.Rust);
        Color[] colours = isRusty ? _look.Rust : _look.Plates;
        if (colours.Length < 2)
        {
            return colours.Length == 1 ? colours[0] : _look.Top;
        }

        float at = Mathf.Clamp(cell.Patch + ((cell.Luck(200 + number) - 0.5f) * 0.4f), 0f, 1f) * (colours.Length - 1);
        int low = Mathf.Min((int)at, colours.Length - 2);
        return colours[low].Lerp(colours[low + 1], at - low);
    }

    /// <summary>What a heap has towards a cell beside it: nothing where that goes on, a wall where the ground is at another height, else its foot, which has slid down where Workers took a piece.</summary>
    /// <param name="outwards">The step to that cell.</param>
    /// <param name="first">The corners of this side, as steps of half a metre from the first of the cell.</param>
    private void AddSide(HeapCell cell, Neighbour next, Vector2I outwards, Vector2I first, Vector2I last, int side)
    {
        Vector2I between = (first + last) / 2;
        (Vector3 a, Vector3 b, Vector3 c) = (cell.Corner(first.X, first.Y), cell.Corner(between.X, between.Y), cell.Corner(last.X, last.Y));
        int nextCell = _columns.CellOf(cell.X + outwards.X, cell.Z + outwards.Y);
        if (next == Neighbour.Standing || Mathf.Abs(_columns.GroundAt(nextCell) - cell.Ground) > 0.01f)
        {
            AddWall(next, nextCell, cell.Ground, a, b, c);
            return;
        }

        Vector3 out3 = new(outwards.X, 0f, outwards.Y);
        bool isCut = next == Neighbour.Broken;
        (Vector3 footA, Vector3 footB, Vector3 footC) = (Foot(first, a), Foot(between, b), Foot(last, c));
        AddBed(cell, a, footB, b, 8 + side);
        AddBed(cell, a, footA, footB, 12 + side);
        AddBed(cell, b, footC, c, 16 + side);
        AddBed(cell, b, footB, footC, 20 + side);
        if (cell.Lift > 0f)
        {
            return;
        }

        if (isCut)
        {
            AddCutPlates(cell, side, a, b, footA, footB, footC);
        }
        else
        {
            AddLoosePlates(cell, side, footA, footC, out3);
        }

        Vector3 Foot(Vector2I corner, Vector3 top)
        {
            float y = cell.Ground - HeapFooting + cell.Lift;
            if (isCut)
            {
                return (top + (out3 * (0.25f + ((top.Y - cell.Ground) * 0.3f)))) with { Y = y };
            }

            Vector2 foot = cell.Heap.FootOf((cell.X * 2) + corner.X, (cell.Z * 2) + corner.Y);
            return new Vector3(foot.X, y, foot.Y);
        }
    }

    /// <summary>Plates on a slope that somebody dug at, some of them bare metal.</summary>
    private void AddCutPlates(HeapCell cell, int side, Vector3 a, Vector3 b, Vector3 footA, Vector3 footB, Vector3 footC)
    {
        for (int i = 0; i < 2; i++)
        {
            float luck = LandNoise.Hash(cell.X, cell.Z + i, 233 + side);
            Vector3 on = (i == 0 ? a : b).Lerp(i == 0 ? footB : footC, 0.35f + (0.45f * LandNoise.Hash(cell.X + i, cell.Z, 230 + side)));
            Vector3 up = Upwards((b - footA).Cross(a - footB));
            up = (up + (new Vector3(LandNoise.Hash(cell.X + i, cell.Z, 231) - 0.5f, 0f, LandNoise.Hash(cell.X, cell.Z + i, 232) - 0.5f) * 0.7f)).Normalized();
            float length = 0.7f + (0.7f * luck);
            Color colour = LandNoise.Hash(cell.X, cell.Z + i, 235 + side) < 0.45f ? _look.Fresh : PlateColour(cell, i);
            AddPlate(on + (up * 0.08f), Turned(up, cell.Luck(236 + i)), up, new Vector2(length, length * 0.65f), 0f, 0.8f, colour, hasSeams: false);
        }
    }

    /// <summary>Plates that lie on the ground before a heap, more on one stretch than on the next.</summary>
    private void AddLoosePlates(HeapCell cell, int side, Vector3 footA, Vector3 footC, Vector3 outwards)
    {
        float loose = 0.42f + (0.4f * LandNoise.Smooth(cell.Middle.X / 4f, cell.Middle.Y / 4f, 115));
        for (int i = 0; i < 2; i++)
        {
            if (LandNoise.Hash(cell.X + (i * 7), cell.Z, 250 + side) > loose)
            {
                continue;
            }

            float away = LandNoise.Hash(cell.X, cell.Z + (i * 7), 251 + side);
            Vector3 on = footA.Lerp(footC, LandNoise.Hash(cell.X + i, cell.Z, 252 + side)) + (outwards * ((away * away * 1.1f) - 0.15f));
            Vector3 up = new Vector3((LandNoise.Hash(cell.X, cell.Z + i, 253) - 0.5f) * 0.22f, 1f, (LandNoise.Hash(cell.X + i, cell.Z, 254) - 0.5f) * 0.22f).Normalized();
            float length = 0.47f + (0.75f * (1f - away) * LandNoise.Hash(cell.X + i, cell.Z, 255 + side));
            AddBoard(on with { Y = cell.Ground + 0.07f }, Turned(up, cell.Luck(256 + i + side)), up, new Vector3(length, length * 0.65f, 0.07f), PlateColour(cell, 3 + i));
        }
    }

    /// <summary>A plate of a hull around <paramref name="at"/>, of strips that bend round it, narrower at one end, with dark seams between them.</summary>
    /// <param name="size">How long and how wide it is.</param>
    /// <param name="bend">How far its ends hang down, as a part of its length.</param>
    /// <param name="taper">How wide its narrow end is, as a part of the other.</param>
    private void AddPlate(Vector3 at, Vector3 along, Vector3 up, Vector2 size, float bend, float taper, Color colour, bool hasSeams)
    {
        Vector3 aside = up.Cross(along).Normalized();
        Vector3 down = up * -PlateThickness;
        Color edge = Shade(colour, 0.03f);
        for (int i = 0; i < Strips; i++)
        {
            (Vector3 a, Vector3 b) = Line(i);
            (Vector3 d, Vector3 c) = Line(i + 1);
            AddQuad(a, b, c, d, up, Shade(colour, (i - 1) * 0.008f));
            AddQuad(a + down, d + down, d, a, -aside, edge);
            AddQuad(b + down, c + down, c, b, aside, edge);
            AddShade(a, b, c);
            AddShade(a, c, d);
            if (i == 0)
            {
                AddQuad(a + down, b + down, b, a, -along, edge);
            }

            if (i == Strips - 1)
            {
                AddQuad(d + down, c + down, c, d, along, edge);
            }
            else if (hasSeams)
            {
                (Vector3 wide, Vector3 over) = (along * 0.035f, up * 0.012f);
                AddQuad(d - wide + over, c - wide + over, c + wide + over, d + wide + over, up, Shade(colour, -0.07f));
            }
        }

        (Vector3 Left, Vector3 Right) Line(int number)
        {
            float t = ((float)number / Strips) - 0.5f;
            Vector3 middle = at + (along * size.X * t) - (up * size.X * bend * 4f * t * t);
            Vector3 half = aside * (size.Y * 0.5f * Mathf.Lerp(1f, taper, t + 0.5f));
            return (middle - half, middle + half);
        }
    }

    /// <summary>A board around <paramref name="at"/>, its flat side along <paramref name="up"/>.</summary>
    /// <param name="size">How long, wide and thick it is.</param>
    private void AddBoard(Vector3 at, Vector3 along, Vector3 up, Vector3 size, Color colour)
    {
        (Vector3 l, Vector3 w, Vector3 t) = (along * (size.X * 0.5f), up.Cross(along).Normalized() * (size.Y * 0.5f), up * (size.Z * 0.5f));
        Color edge = Shade(colour, 0.03f);
        AddQuad(at - l - w + t, at + l - w + t, at + l + w + t, at - l + w + t, up, colour);
        AddQuad(at - l - w - t, at + l - w - t, at + l - w + t, at - l - w + t, -w, edge);
        AddQuad(at - l + w - t, at + l + w - t, at + l + w + t, at - l + w + t, w, edge);
        AddQuad(at - l - w - t, at - l + w - t, at - l + w + t, at - l - w + t, -l, edge);
        AddQuad(at + l - w - t, at + l + w - t, at + l + w + t, at + l - w + t, l, edge);
        AddShade(at - l - w + t, at + l - w + t, at + l + w + t);
        AddShade(at - l - w + t, at + l + w + t, at - l + w + t);
    }

    private void AddQuad(Vector3 a, Vector3 b, Vector3 c, Vector3 d, Vector3 outwards, Color colour)
    {
        if (Land.Facets.NormalOf(a, b, c).Dot(outwards) < 0f)
        {
            (b, d) = (d, b);
        }

        Facet(a, b, c, colour, default);
        Facet(a, c, d, colour, default);
    }
}
