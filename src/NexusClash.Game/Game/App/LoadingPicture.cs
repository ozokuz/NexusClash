using Godot;

namespace NexusClash.App;

/// <summary>
/// What the player sees while a match is built, which holds up the main thread for seconds. It is drawn at once, before the scene changes, and goes when the new scene has been drawn under it.
/// </summary>
public sealed partial class LoadingPicture : Node2D
{
    private const string LayerName = "LoadingPicture";
    private const string Text = "Preparing the Map…";
    private const int FontSize = 28;

    /// <summary>The layer over the HUD, the screens and the tooltips.</summary>
    private const int AboveAll = 1000;
    private static readonly Color _ground = new(0.055f, 0.065f, 0.075f);
    private static readonly Color _ink = new(0.86f, 0.88f, 0.86f);

    private int _framesWithScene;

    public static void Show(SceneTree tree)
    {
        if (DisplayServer.GetName() == "headless" || tree.Root.HasNode(LayerName))
        {
            return;
        }

        CanvasLayer layer = new() { Name = LayerName, Layer = AboveAll };
        LoadingPicture picture = new() { Name = "Picture" };
        layer.AddChild(picture);
        tree.Root.AddChild(layer);
        picture.Paint();

        // Godot would put the layer over the others only at the end of the frame.
        RenderingServer.ViewportSetCanvasStacking(tree.Root.GetViewportRid(), layer.GetCanvas(), AboveAll, 0);
        RenderingServer.ForceDraw();
    }

    public override void _Draw() => Paint();

    public override void _Process(double delta)
    {
        // The scene of the match is there from the frame after the change; the second one has drawn it.
        if (GetTree().CurrentScene != null && ++_framesWithScene > 1)
        {
            GetParent().QueueFree();
        }
    }

    /// <summary>Draws straight to the canvas item, as nothing waits for the frame in which Godot would call <see cref="_Draw"/>.</summary>
    private void Paint()
    {
        Vector2 size = GetViewport().GetVisibleRect().Size;
        Font font = ThemeDB.GetProjectTheme()?.DefaultFont ?? ThemeDB.FallbackFont;
        RenderingServer.CanvasItemAddRect(GetCanvasItem(), new Rect2(Vector2.Zero, size), _ground);
        font.DrawString(GetCanvasItem(), new Vector2(0f, size.Y * 0.5f), Text, HorizontalAlignment.Center, size.X, FontSize, _ink);
    }
}
