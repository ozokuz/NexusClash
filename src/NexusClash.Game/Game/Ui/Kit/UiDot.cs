using Godot;

namespace NexusClash.Ui.Kit;

/// <summary>
/// A round marker, drawn from one shared texture: the engine makes new GPU buffers for every circle it draws, which for the markers of a
/// large match took 5 ms a frame.
/// </summary>
public static class UiDot
{
    private const int Pixels = 16;

    private static ImageTexture? _texture;

    /// <summary>The white disc it draws.</summary>
    public static Texture2D Texture => _texture ??= Make();

    public static void Draw(CanvasItem on, Vector2 at, float radius, Color tint)
    {
        System.ArgumentNullException.ThrowIfNull(on);
        on.DrawTextureRect(Texture, new Rect2(at - new Vector2(radius, radius), new Vector2(radius, radius) * 2f), false, tint);
    }

    private static ImageTexture Make()
    {
        using var image = Image.CreateEmpty(Pixels, Pixels, false, Image.Format.Rgba8);
        const float half = Pixels * 0.5f;
        Vector2 middle = new(half, half);
        for (int y = 0; y < Pixels; y++)
        {
            for (int x = 0; x < Pixels; x++)
            {
                float inside = half - middle.DistanceTo(new Vector2(x + 0.5f, y + 0.5f));
                image.SetPixel(x, y, new Color(1f, 1f, 1f, Mathf.Clamp(inside, 0f, 1f)));
            }
        }

        return ImageTexture.CreateFromImage(image);
    }
}
