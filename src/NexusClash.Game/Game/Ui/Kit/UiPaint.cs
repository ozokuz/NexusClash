using System;
using System.Collections.Generic;
using Godot;

namespace NexusClash.Ui.Kit;

/// <summary>
/// How a look draws one surface, from the back to the front: a shadow, a fill that is lighter at the top, a texture and a shine over it, light and dark lines at its edges, a
/// bar at its left, and a rim or an outline round it. What isn't set isn't drawn. All of it is rectangles with textures, which the engine draws in batches.
/// </summary>
[Tool]
[GlobalClass]
public sealed partial class UiPaint : Resource
{
    private const float LineWidth = 1f;
    private const int FillSteps = 32;
    private const int RimSteps = 128;
    private const int ShadowCore = 4;
    private const int ShineSteps = 64;
    private const float ShineCentre = 0.36f;
    private const float ShineReach = 0.3f;

    private static readonly Dictionary<(Color Top, Color Bottom), Texture2D> _fills = [];
    private static readonly Dictionary<int, Texture2D> _shadows = [];

    private static Texture2D? _shine;

    private (Texture2D Across, Texture2D Down)? _rim;

    /// <summary>The surface, as <see cref="UiFrame.Surface"/> names it. With "_hover", "_pressed" or "_disabled" behind it, it is that state of the surface alone.</summary>
    [Export] public string Surface { get; set; } = string.Empty;

    [ExportGroup("Fill")]
    [Export] public Color Top { get; set; } = Colors.Transparent;
    [Export] public Color Bottom { get; set; } = Colors.Transparent;
    /// <summary>Tiled at its own size, over the fill.</summary>
    [Export] public Texture2D? Texture { get; set; }
    [Export] public Color TextureTint { get; set; } = Colors.White;
    /// <summary>A soft light that falls slantwise across it, as on polished metal.</summary>
    [Export] public Color Shine { get; set; } = Colors.Transparent;
    /// <summary>Draws the fill as a disc with <see cref="Outline"/> round it, and nothing else.</summary>
    [Export] public bool IsRound { get; set; }

    [ExportGroup("Edges")]
    /// <summary>The line along the top.</summary>
    [Export] public Color Light { get; set; } = Colors.Transparent;
    /// <summary>The line along the bottom.</summary>
    [Export] public Color Shade { get; set; } = Colors.Transparent;
    /// <summary>The line down each side.</summary>
    [Export] public Color SideLine { get; set; } = Colors.Transparent;
    /// <summary>A dark line down its left edge, which cuts it off from what is beside it, and the light line that <see cref="CutLight"/> puts behind that.</summary>
    [Export] public Color Cut { get; set; } = Colors.Transparent;
    [Export] public Color CutLight { get; set; } = Colors.Transparent;
    [Export] public Color Bar { get; set; } = Colors.Transparent;
    [Export] public float BarWidth { get; set; }
    /// <summary>The colours of the rim from the top left corner to the bottom right one.</summary>
    [Export] public Gradient? Rim { get; set; }
    [Export] public float RimWidth { get; set; }
    [Export] public Color Outline { get; set; } = Colors.Transparent;
    [Export] public float OutlineWidth { get; set; }
    /// <summary>A thin line just inside the outline, which keeps it clear on a fill of its own colour.</summary>
    [Export] public Color InnerLine { get; set; } = Colors.Transparent;

    [ExportGroup("Shadow")]
    [Export] public Color Shadow { get; set; } = Colors.Transparent;
    [Export] public int ShadowSize { get; set; }
    [Export] public float ShadowDrop { get; set; }

    public bool IsSeen => Top.A > 0.01f || Bottom.A > 0.01f || BarWidth > 0f || RimWidth > 0f || OutlineWidth > 0f || Light.A > 0.01f || Shade.A > 0.01f || SideLine.A > 0.01f || Cut.A > 0.01f;

    public Color FillIn(UiFrameState state, UiLook look) => look.InState(Top.Lerp(Bottom, 0.5f), state);

    /// <param name="item">What it draws on.</param>
    /// <param name="rect">Where.</param>
    /// <param name="state">What the player does with it.</param>
    /// <param name="look">The look it is part of.</param>
    /// <param name="scale">How many pixels of the screen one of the UI is wide: its thin lines are whole pixels, so that all are equally wide.</param>
    public void Draw(Rid item, Rect2 rect, UiFrameState state, UiLook look, float scale = 1f)
    {
        ArgumentNullException.ThrowIfNull(look);
        if (IsRound)
        {
            DrawDisc(item, rect, Outline);
            DrawDisc(item, rect.Grow(-OutlineWidth), Top);
            return;
        }

        if (ShadowSize > 0 && Shadow.A > 0f)
        {
            DrawShadow(item, rect);
        }

        Color top = look.InState(Top, state);
        Color bottom = look.InState(Bottom, state);
        if (top.A > 0f || bottom.A > 0f)
        {
            if (top == bottom)
            {
                RenderingServer.CanvasItemAddRect(item, rect, top);
            }
            else
            {
                RenderingServer.CanvasItemAddTextureRect(item, rect, FillFrom(top, bottom).GetRid());
            }
        }

        if (Texture != null)
        {
            RenderingServer.CanvasItemAddTextureRect(item, rect, Texture.GetRid(), tile: true, TextureTint);
        }

        if (Shine.A > 0f && state != UiFrameState.Disabled)
        {
            RenderingServer.CanvasItemAddTextureRect(item, rect, (_shine ??= ShineAcross()).GetRid(), modulate: look.InState(Shine, state));
        }

        float line = WholePixels(LineWidth, scale);
        float outline = WholePixels(OutlineWidth, scale);
        // What is pressed in catches the light at its lower edge.
        bool isPressed = state == UiFrameState.Pressed;
        DrawEdges(item, rect.Grow(-outline), look.InState(isPressed ? Shade : Light, state), look.InState(isPressed ? Light : Shade, state), line);
        DrawBorder(item, rect, outline, look.InState(Outline, state));
        DrawBorder(item, rect.Grow(-outline), line, InnerLine);
        DrawBar(item, new Rect2(rect.Position, new Vector2(BarWidth, rect.Size.Y)), look.InState(Bar, state));
        if (Rim != null && RimWidth > 0f)
        {
            float hover = 1f + (2f * look.HoverLight);
            Color tint = state == UiFrameState.Hover ? new Color(hover, hover, hover) : look.InState(Colors.White, state);
            DrawRim(item, rect, WholePixels(RimWidth, scale), tint);
        }
    }

    /// <summary>A line of <paramref name="width"/> UI pixels, made as wide as the nearest number of whole pixels of the screen, so that it is equally wide everywhere.</summary>
    private static float WholePixels(float width, float scale) => width <= 0f ? 0f : Mathf.Max(1f, Mathf.Floor((width * scale) + 0.5f)) / scale;

    private void DrawEdges(Rid item, Rect2 rect, Color top, Color bottom, float width)
    {
        DrawBar(item, new Rect2(rect.Position, new Vector2(rect.Size.X, width)), top);
        DrawBar(item, new Rect2(rect.Position.X, rect.End.Y - width, rect.Size.X, width), bottom);
        var side = new Rect2(rect.Position + new Vector2(0f, width), new Vector2(width, rect.Size.Y - width));
        DrawBar(item, side, SideLine);
        DrawBar(item, side with { Position = new Vector2(rect.End.X - width, side.Position.Y) }, SideLine);
        var cut = new Rect2(rect.Position, new Vector2(width, rect.Size.Y));
        DrawBar(item, cut, Cut);
        DrawBar(item, cut with { Position = rect.Position + new Vector2(width, 0f) }, CutLight);
    }

    private static void DrawBar(Rid item, Rect2 rect, Color colour)
    {
        if (colour.A > 0f && rect.HasArea())
        {
            RenderingServer.CanvasItemAddRect(item, rect, colour);
        }
    }

    private static void DrawBorder(Rid item, Rect2 rect, float width, Color colour)
    {
        if (width <= 0f || colour.A <= 0f || !rect.HasArea())
        {
            return;
        }

        foreach (Rect2 side in Sides(rect, width))
        {
            RenderingServer.CanvasItemAddRect(item, side, colour);
        }
    }

    /// <summary>The top, bottom, left and right side of a border inside <paramref name="rect"/>, which cover no point twice.</summary>
    private static Rect2[] Sides(Rect2 rect, float width) =>
    [
        new(rect.Position, new Vector2(rect.Size.X, width)),
        new(rect.Position.X, rect.End.Y - width, rect.Size.X, width),
        new(rect.Position.X, rect.Position.Y + width, width, rect.Size.Y - (2f * width)),
        new(rect.End.X - width, rect.Position.Y + width, width, rect.Size.Y - (2f * width)),
    ];

    /// <summary>The light falls across the rim: along each side it goes on from where the corner before it left off.</summary>
    private void DrawRim(Rid item, Rect2 rect, float width, Color tint)
    {
        (Texture2D across, Texture2D down) = _rim ??= (Strip(RimSteps, isUpright: false, Rim!.Sample), Strip(RimSteps, isUpright: true, Rim!.Sample));
        float round = Mathf.Max(1f, rect.Size.X + rect.Size.Y);
        foreach (Rect2 side in Sides(rect, width))
        {
            Vector2 from = side.Position - rect.Position;
            float start = (from.X + from.Y) / round * RimSteps;
            bool isUpright = side.Size.X <= width;
            float length = (isUpright ? side.Size.Y : side.Size.X) / round * RimSteps;
            Rect2 part = isUpright ? new Rect2(0f, start, 1f, length) : new Rect2(start, 0f, length, 1f);
            RenderingServer.CanvasItemAddTextureRectRegion(item, side, (isUpright ? down : across).GetRid(), part, tint);
        }
    }

    private void DrawShadow(Rid item, Rect2 rect)
    {
        if (!_shadows.TryGetValue(ShadowSize, out Texture2D? texture))
        {
            texture = _shadows[ShadowSize] = SoftSquare(ShadowSize);
        }

        Rect2 place = rect.Grow(ShadowSize * 0.5f);
        place.Position += new Vector2(0f, ShadowDrop);
        Vector2 corner = new(ShadowSize, ShadowSize);
        RenderingServer.CanvasItemAddNinePatch(item, place, new Rect2(Vector2.Zero, texture.GetSize()), texture.GetRid(), corner, corner, modulate: Shadow);
    }

    private static void DrawDisc(Rid item, Rect2 rect, Color colour)
    {
        if (colour.A > 0f)
        {
            RenderingServer.CanvasItemAddTextureRect(item, rect, UiDot.Texture.GetRid(), modulate: colour);
        }
    }

    private static Texture2D FillFrom(Color top, Color bottom)
    {
        if (!_fills.TryGetValue((top, bottom), out Texture2D? fill))
        {
            fill = _fills[(top, bottom)] = Strip(FillSteps, isUpright: true, share => top.Lerp(bottom, share));
        }

        return fill;
    }

    private static ImageTexture Strip(int steps, bool isUpright, Func<float, Color> colourAt)
    {
        using var image = Image.CreateEmpty(isUpright ? 1 : steps, isUpright ? steps : 1, false, Image.Format.Rgba8);
        for (int i = 0; i < steps; i++)
        {
            image.SetPixel(isUpright ? 0 : i, isUpright ? i : 0, colourAt(i / (steps - 1f)));
        }

        return ImageTexture.CreateFromImage(image);
    }

    /// <summary>White that is strongest along a slanted line and fades out to both sides of it.</summary>
    private static ImageTexture ShineAcross()
    {
        using var image = Image.CreateEmpty(ShineSteps, ShineSteps, false, Image.Format.Rgba8);
        for (int y = 0; y < ShineSteps; y++)
        {
            for (int x = 0; x < ShineSteps; x++)
            {
                float along = (x + (0.5f * y)) / (1.5f * (ShineSteps - 1));
                image.SetPixel(x, y, new Color(1f, 1f, 1f, Mathf.SmoothStep(1f, 0f, Mathf.Abs(along - ShineCentre) / ShineReach)));
            }
        }

        return ImageTexture.CreateFromImage(image);
    }

    /// <summary>A white square whose edges fade out over <paramref name="size"/> pixels.</summary>
    private static ImageTexture SoftSquare(int size)
    {
        int side = (2 * size) + ShadowCore;
        using var image = Image.CreateEmpty(side, side, false, Image.Format.Rgba8);
        for (int y = 0; y < side; y++)
        {
            for (int x = 0; x < side; x++)
            {
                image.SetPixel(x, y, new Color(1f, 1f, 1f, Fade(x) * Fade(y)));
            }
        }

        return ImageTexture.CreateFromImage(image);

        float Fade(int at) => Mathf.SmoothStep(0f, 1f, (Mathf.Min(at, side - 1 - at) + 0.5f) / size);
    }
}
