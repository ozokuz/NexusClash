using Godot;

namespace NexusClash.Ui.Kit;

/// <summary>
/// The title bar of a dialog, drawn behind the title or the row of it that this is a child of: across the whole panel, from its top edge to a little
/// below the title, which rises to the middle of it. In a look whose title bars can't be seen, the title stays where the dialog puts it.
/// </summary>
public sealed partial class UiTitleBand : Node2D
{
    private const string Surface = "header";

    /// <summary>How far below the title it ends.</summary>
    [Export] private float _below = 6f;

    private Control _title = null!;
    private Container _column = null!;
    private PanelContainer _panel = null!;

    private static UiPaint Paint => UiLook.Shown.PaintOf(Surface);

    public override void _EnterTree()
    {
        _title = GetParent<Control>();
        _column = _title.GetParent<Container>();
        Node above = _column;
        while (above is not PanelContainer)
        {
            above = above.GetParent();
        }

        _panel = (PanelContainer)above;
        _title.ThemeChanged += _column.QueueSort;
        _column.SortChildren += Place;
        _panel.Resized += QueueRedraw;
    }

    public override void _ExitTree()
    {
        _title.ThemeChanged -= _column.QueueSort;
        _column.SortChildren -= Place;
        _panel.Resized -= QueueRedraw;
    }

    public override void _Draw()
    {
        if (Paint.IsSeen)
        {
            float middle = _title.Size.Y * 0.5f;
            Vector2 corner = Corner();
            Paint.Draw(GetCanvasItem(), new Rect2(corner, new Vector2(_panel.Size.X, 2f * (middle - corner.Y))), UiFrameState.Normal, UiLook.Shown, GetViewportTransform().Scale.X);
        }
    }

    /// <summary>The panel's top left corner, as seen from the title.</summary>
    private Vector2 Corner() => _title.GetGlobalTransform().AffineInverse() * _panel.GlobalPosition;

    /// <summary>The column has just put the title in its place.</summary>
    private void Place()
    {
        if (Paint.IsSeen)
        {
            float height = _title.Size.Y + _below - Corner().Y;
            float middle = (_title.Size.Y * 0.5f) - Corner().Y;
            _title.Position -= new Vector2(0f, Mathf.Round(middle - (height * 0.5f)));
        }

        QueueRedraw();
    }
}
