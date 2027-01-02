using Godot;

namespace NexusClash.App;

/// <summary>
/// What the player sees while a match is made. It is drawn at once, before the scene changes, moves while the Map is generated, and goes when the new scene has been drawn under it. It stands still only while the scene is built, which holds up the main thread.
/// Authored in loading_picture.tscn, on a layer over the HUD, the screens and the tooltips.
/// </summary>
public sealed partial class LoadingPicture : Control
{
    private const string ScenePath = "res://Game/App/loading_picture.tscn";
    private const string LayerName = "LoadingPicture";
    private const string ThemeType = "LoadingPicture";

    [Export] private string _text = string.Empty;

    /// <summary>How many dots light up one after the other, how far apart they are in pixels, and how long one round takes in seconds.</summary>
    private const int Dots = 3;
    private const float DotGap = 22f;
    private const float DotRadius = 5f;
    private const double Round = 1.2;

    private int _framesWithScene;
    private double _seconds;

    public static void Show(SceneTree tree)
    {
        if (DisplayServer.GetName() == "headless" || tree.Root.HasNode(LayerName))
        {
            return;
        }

        CanvasLayer layer = ResourceCache.Load<PackedScene>(ScenePath).Instantiate<CanvasLayer>();
        tree.Root.AddChild(layer);
        layer.GetChild<LoadingPicture>(0).Paint();

        // Godot would put the layer over the others only at the end of the frame.
        RenderingServer.ViewportSetCanvasStacking(tree.Root.GetViewportRid(), layer.GetCanvas(), layer.Layer, 0);
        RenderingServer.ForceDraw();
    }

    public override void _Draw() => Paint();

    public override void _Process(double delta)
    {
        _seconds += delta;
        QueueRedraw();

        // The scene of the match is there from the frame after the change; the second one has drawn it.
        if (GetTree().CurrentScene is not null and not MatchLoading && ++_framesWithScene > 1)
        {
            GetParent().QueueFree();
        }
    }

    /// <summary>Draws straight to the canvas item, as nothing waits for the frame in which Godot would call <see cref="_Draw"/>.</summary>
    private void Paint()
    {
        Vector2 size = GetViewport().GetVisibleRect().Size;
        RenderingServer.CanvasItemAddRect(GetCanvasItem(), new Rect2(Vector2.Zero, size), GetThemeColor("ground", ThemeType));
        GetThemeFont("font", ThemeType).DrawString(
            GetCanvasItem(), new Vector2(0f, size.Y * 0.5f), _text, HorizontalAlignment.Center, size.X, GetThemeFontSize("font_size", ThemeType), GetThemeColor("font_color", ThemeType));
        for (int i = 0; i < Dots; i++)
        {
            Vector2 at = new((size.X * 0.5f) + ((i - ((Dots - 1) * 0.5f)) * DotGap), (size.Y * 0.5f) + (DotGap * 1.5f));
            bool isLit = (int)(_seconds / Round * Dots) % Dots == i;
            RenderingServer.CanvasItemAddCircle(GetCanvasItem(), at, DotRadius, GetThemeColor("font_color", ThemeType) with { A = isLit ? 1f : 0.3f });
        }
    }
}
