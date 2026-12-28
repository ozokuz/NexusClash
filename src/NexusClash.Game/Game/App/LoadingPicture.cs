using Godot;

namespace NexusClash.App;

/// <summary>
/// What the player sees while a match is built, which holds up the main thread for seconds. It is drawn at once, before the scene changes, and goes when the new scene has been drawn under it.
/// Authored in loading_picture.tscn, on a layer over the HUD, the screens and the tooltips.
/// </summary>
public sealed partial class LoadingPicture : Control
{
    private const string ScenePath = "res://Game/App/loading_picture.tscn";
    private const string LayerName = "LoadingPicture";
    private const string ThemeType = "LoadingPicture";

    [Export] private string _text = string.Empty;

    private int _framesWithScene;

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
        RenderingServer.CanvasItemAddRect(GetCanvasItem(), new Rect2(Vector2.Zero, size), GetThemeColor("ground", ThemeType));
        GetThemeFont("font", ThemeType).DrawString(
            GetCanvasItem(), new Vector2(0f, size.Y * 0.5f), _text, HorizontalAlignment.Center, size.X, GetThemeFontSize("font_size", ThemeType), GetThemeColor("font_color", ThemeType));
    }
}
