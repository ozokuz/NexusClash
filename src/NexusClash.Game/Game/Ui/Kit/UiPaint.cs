using System;
using System.Collections.Generic;
using Godot;

namespace NexusClash.Ui.Kit;

/// <summary>
/// How a look draws one surface, from the back to the front: a shadow, a fill that is lighter at the top, a texture and a shine over it, a shadow that falls into it, light and dark lines at its
/// edges, a bar at its left, a mark at its right, and a rim or an outline round it. What isn't set isn't drawn. All of it is rectangles with textures, which the engine draws in batches.
/// </summary>
[Tool]
[GlobalClass]
public sealed partial class UiPaint : Resource
{
    private const float LineWidth = 1f;
    private const int FillSteps = 32;
    private const float MiddleAt = 0.42f;
    private const int RimSteps = 128;
    private const int ShadowCore = 4;
    private const int ShineSteps = 64;
    private const float ShineCentre = 0.36f;
    private const float ShineReach = 0.3f;
    private const int InnerSteps = 16;
    private const float SideOfInner = 0.55f;

    private static readonly Dictionary<(Color Top, Color Middle, Color Bottom), Texture2D> _fills = [];
    private static readonly Dictionary<int, Texture2D> _shadows = [];

    private static Texture2D? _shine;
    private static (Texture2D Top, Texture2D Left, Texture2D Right)? _inner;

    private (Texture2D Across, Texture2D Down)? _rim;

    /// <summary>The surface, as <see cref="UiFrame.Surface"/> names it. With "_hover", "_pressed" or "_disabled" behind it, it is that state of the surface alone.</summary>
    [Export] public string Surface { get; set; } = string.Empty;

    [ExportGroup("Fill")]
    [Export] public Color Top { get; set; } = Colors.Transparent;
    /// <summary>Left out, the fill is <see cref="Top"/> all over.</summary>
    [Export] public Color Bottom { get; set; } = Colors.Transparent;
    /// <summary>The fill a little above half way down, where it stops getting darker as fast; left out, it gets darker evenly.</summary>
    [Export] public Color Middle { get; set; } = Colors.Transparent;
    /// <summary>Tiled at its own size, over the fill.</summary>
    [Export] public Texture2D? Texture { get; set; }
    [Export] public Color TextureTint { get; set; } = Colors.White;
    /// <summary>A soft light that falls slantwise across it, as on polished metal.</summary>
    [Export] public Color Shine { get; set; } = Colors.Transparent;
    /// <summary>What lies behind it shows through its fill, blurred (<see cref="UiGlass"/>).</summary>
    [Export] public bool IsGlass { get; set; }
    /// <summary>How thick it is, across the middle of its place; left out, it fills that.</summary>
    [Export] public float Thickness { get; set; }
    /// <summary>Draws the fill as a disc with <see cref="Outline"/> round it, and nothing else.</summary>
    [Export] public bool IsRound { get; set; }

    [ExportGroup("Edges")]
    /// <summary>The line along the top.</summary>
    [Export] public Color Light { get; set; } = Colors.Transparent;
    /// <summary>The line along the bottom.</summary>
    [Export] public Color Shade { get; set; } = Colors.Transparent;
    /// <summary>The line down each side.</summary>
    [Export] public Color SideLine { get; set; } = Colors.Transparent;
    /// <summary>A dark line down its left edge, which cuts it off from what is beside it or, with a <see cref="Mark"/>, that off from the rest, and the light line that <see cref="CutLight"/> puts behind that.</summary>
    [Export] public Color Cut { get; set; } = Colors.Transparent;
    [Export] public Color CutLight { get; set; } = Colors.Transparent;
    /// <summary>A thicker edge along the bottom, inside the outline.</summary>
    [Export] public Color Foot { get; set; } = Colors.Transparent;
    [Export] public float FootWidth { get; set; }
    [Export] public Color Bar { get; set; } = Colors.Transparent;
    [Export] public float BarWidth { get; set; }
    /// <summary>How far inside the edge <see cref="Foot"/> and <see cref="Bar"/> lie, such as within a frame.</summary>
    [Export] public float AccentInset { get; set; }
    /// <summary>The colours of the rim from the top left corner to the bottom right one.</summary>
    [Export] public Gradient? Rim { get; set; }
    [Export] public float RimWidth { get; set; }
    [Export] public Color Outline { get; set; } = Colors.Transparent;
    [Export] public float OutlineWidth { get; set; }
    /// <summary>A thin line just inside the outline, which keeps it clear on a fill of its own colour.</summary>
    [Export] public Color InnerLine { get; set; } = Colors.Transparent;

    [ExportGroup("Corners")]
    /// <summary>A thin mark inside its top left corner and one inside its bottom right one.</summary>
    [Export] public Color Corner { get; set; } = Colors.Transparent;
    /// <summary>How long each of their lines is.</summary>
    [Export] public float CornerLength { get; set; }
    /// <summary>How far inside they are.</summary>
    [Export] public float CornerInset { get; set; }

    [ExportGroup("Strip")]
    /// <summary>A strip of another make that lies along its top, outside it, so that it takes no room from what the surface holds.</summary>
    [Export] public UiPaint? Strip { get; set; }
    [Export] public float StripHeight { get; set; }

    [ExportGroup("Mark")]
    /// <summary>A picture in a part of its own at the right, such as the arrow of a dropdown.</summary>
    [Export] public Texture2D? Mark { get; set; }
    /// <summary>How wide that part is, but never wider than it is high.</summary>
    [Export] public float MarkRoom { get; set; }

    [ExportGroup("Shadow")]
    [Export] public Color Shadow { get; set; } = Colors.Transparent;
    [Export] public int ShadowSize { get; set; }
    [Export] public float ShadowDrop { get; set; }
    /// <summary>A soft shadow from its top edge, and a smaller one from its sides, which makes it a hole. Its edges stay as they are while it is pressed.</summary>
    [Export] public Color InnerShadow { get; set; } = Colors.Transparent;
    [Export] public float InnerShadowSize { get; set; }

    public bool IsSeen => Top.A > 0.01f || Bottom.A > 0.01f || BarWidth > 0f || RimWidth > 0f || OutlineWidth > 0f || FootWidth > 0f || Light.A > 0.01f || Shade.A > 0.01f || SideLine.A > 0.01f || Cut.A > 0.01f;

    private Color Low => Bottom == Colors.Transparent ? Top : Bottom;

    public Color FillIn(UiFrameState state, UiLook look) => look.InState(Top.Lerp(Low, 0.5f), state);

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

        if (Thickness > 0f)
        {
            float thick = WholePixels(Thickness, scale);
            rect = new Rect2(rect.Position.X, rect.GetCenter().Y - (thick * 0.5f), rect.Size.X, thick);
        }

        if (ShadowSize > 0 && Shadow.A > 0f)
        {
            DrawShadow(item, rect);
        }

        Color top = look.InState(Top, state);
        Color bottom = look.InState(Low, state);
        if (top.A > 0f || bottom.A > 0f)
        {
            if (top == bottom)
            {
                RenderingServer.CanvasItemAddRect(item, rect, top);
            }
            else
            {
                Color middle = Middle == Colors.Transparent ? top.Lerp(bottom, MiddleAt) : look.InState(Middle, state);
                RenderingServer.CanvasItemAddTextureRect(item, rect, FillFrom(top, middle, bottom).GetRid());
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
        if (InnerShadow.A > 0f && InnerShadowSize > 0f)
        {
            DrawInnerShadow(item, rect);
        }

        // What is pressed in catches the light at its lower edge.
        bool isPressed = state == UiFrameState.Pressed && InnerShadow.A <= 0f;
        DrawEdges(item, rect.Grow(-outline), look.InState(isPressed ? Shade : Light, state), look.InState(isPressed ? Light : Shade, state), line);
        float foot = WholePixels(FootWidth, scale);
        Rect2 inner = rect.Grow(-WholePixels(AccentInset, scale));
        DrawBar(item, new Rect2(inner.Position.X, inner.End.Y - foot, inner.Size.X, foot), look.InState(Foot, state));
        DrawBorder(item, rect, outline, look.InState(Outline, state));
        DrawBorder(item, rect.Grow(-outline), line, InnerLine);
        DrawCorners(item, rect.Grow(-CornerInset), line);
        DrawMark(item, rect, state, look);
        DrawBar(item, new Rect2(inner.Position, new Vector2(BarWidth, inner.Size.Y)), look.InState(Bar, state));
        if (Rim != null && RimWidth > 0f)
        {
            float hover = 1f + (2f * look.HoverLight);
            Color tint = state == UiFrameState.Hover ? new Color(hover, hover, hover) : look.InState(Colors.White, state);
            DrawRim(item, rect, WholePixels(RimWidth, scale), tint);
        }

        Strip?.Draw(item, new Rect2(rect.Position - new Vector2(0f, StripHeight), new Vector2(rect.Size.X, StripHeight)), UiFrameState.Normal, look, scale);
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
        // The part of a mark lies between the lines along the top and the bottom.
        Rect2 cut = Mark == null ? new Rect2(rect.Position, new Vector2(width, rect.Size.Y)) : new Rect2(MarkPart(rect).Position + new Vector2(0f, width), new Vector2(width, rect.Size.Y - (2f * width)));
        DrawBar(item, cut, Cut);
        DrawBar(item, cut with { Position = cut.Position + new Vector2(width, 0f) }, CutLight);
    }

    private void DrawCorners(Rid item, Rect2 rect, float width)
    {
        if (Corner.A > 0f && CornerLength > 0f)
        {
            Vector2 end = rect.End - new Vector2(width, width);
            DrawBar(item, new Rect2(rect.Position, new Vector2(CornerLength, width)), Corner);
            DrawBar(item, new Rect2(rect.Position + new Vector2(0f, width), new Vector2(width, CornerLength - width)), Corner);
            DrawBar(item, new Rect2(rect.End.X - CornerLength, end.Y, CornerLength, width), Corner);
            DrawBar(item, new Rect2(end.X, rect.End.Y - CornerLength, width, CornerLength - width), Corner);
        }
    }

    private Rect2 MarkPart(Rect2 rect)
    {
        float room = Mathf.Min(MarkRoom, rect.Size.Y);
        return new Rect2(rect.End.X - room, rect.Position.Y, room, rect.Size.Y);
    }

    private void DrawMark(Rid item, Rect2 rect, UiFrameState state, UiLook look)
    {
        if (Mark != null)
        {
            Vector2 size = Mark.GetSize();
            Color tint = state == UiFrameState.Disabled ? look.InState(Colors.White, state) : Colors.White;
            RenderingServer.CanvasItemAddTextureRect(item, new Rect2(MarkPart(rect).GetCenter() - (size * 0.5f), size), Mark.GetRid(), modulate: tint);
        }
    }

    private void DrawInnerShadow(Rid item, Rect2 rect)
    {
        (Texture2D top, Texture2D left, Texture2D right) = _inner ??= (Side(isUpright: true, isTurned: false), Side(isUpright: false, isTurned: false), Side(isUpright: false, isTurned: true));
        var side = new Vector2(InnerShadowSize * SideOfInner, rect.Size.Y);
        RenderingServer.CanvasItemAddTextureRect(item, new Rect2(rect.Position, new Vector2(rect.Size.X, InnerShadowSize)), top.GetRid(), modulate: InnerShadow);
        RenderingServer.CanvasItemAddTextureRect(item, new Rect2(rect.Position, side), left.GetRid(), modulate: InnerShadow);
        RenderingServer.CanvasItemAddTextureRect(item, new Rect2(rect.End.X - side.X, rect.Position.Y, side.X, side.Y), right.GetRid(), modulate: InnerShadow);

        static Texture2D Side(bool isUpright, bool isTurned) => Fading(InnerSteps, isUpright, share => new Color(1f, 1f, 1f, Mathf.SmoothStep(0f, 1f, isTurned ? share : 1f - share)));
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
        (Texture2D across, Texture2D down) = _rim ??= (Fading(RimSteps, isUpright: false, Rim!.Sample), Fading(RimSteps, isUpright: true, Rim!.Sample));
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

    private static Texture2D FillFrom(Color top, Color middle, Color bottom)
    {
        if (!_fills.TryGetValue((top, middle, bottom), out Texture2D? fill))
        {
            fill = _fills[(top, middle, bottom)] = Fading(FillSteps, isUpright: true, share => share < MiddleAt ? top.Lerp(middle, share / MiddleAt) : middle.Lerp(bottom, (share - MiddleAt) / (1f - MiddleAt)));
        }

        return fill;
    }

    private static ImageTexture Fading(int steps, bool isUpright, Func<float, Color> colourAt)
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
