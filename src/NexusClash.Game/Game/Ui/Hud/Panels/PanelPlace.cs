using Godot;

namespace NexusClash.Ui.Hud.Panels;

/// <summary>
/// Where a panel stands, measured from the edges of the window it is nearest to, so that it means the same place in a window of another size. Sideways it is the panel's near edge
/// that is measured, so a wider panel grows away from the edge; up and down it is always the top edge, so a taller one grows downwards and its header stays put.
/// </summary>
/// <param name="IsRight">Measured from the right edge of the window to that of the panel.</param>
/// <param name="X">How far in from the side, in pixels of the UI.</param>
/// <param name="IsLow">Measured from the bottom edge of the window, up to the top edge of the panel.</param>
/// <param name="Y">How far from there the top edge is.</param>
public readonly record struct PanelPlace(bool IsRight, float X, bool IsLow, float Y)
{
    public static PanelPlace TopLeft(float x, float y) => new(false, x, false, y);

    public static PanelPlace TopRight(float x, float y) => new(true, x, false, y);

    /// <summary>The place of a panel that takes <paramref name="panel"/> of <paramref name="window"/>.</summary>
    public static PanelPlace Of(Rect2 panel, Vector2 window)
    {
        bool isRight = panel.GetCenter().X > window.X * 0.5f;
        bool isLow = panel.Position.Y > window.Y * 0.5f;
        return new PanelPlace(isRight, isRight ? window.X - panel.End.X : panel.Position.X, isLow, isLow ? window.Y - panel.Position.Y : panel.Position.Y);
    }

    /// <summary>What a panel of <paramref name="size"/> takes there. It never leaves <paramref name="window"/>, and of one that is too large the header stays in.</summary>
    public Rect2 In(Vector2 window, Vector2 size)
    {
        var corner = new Vector2(IsRight ? window.X - X - size.X : X, IsLow ? window.Y - Y : Y);
        return new Rect2(corner.Min(window - size).Max(Vector2.Zero), size);
    }
}
