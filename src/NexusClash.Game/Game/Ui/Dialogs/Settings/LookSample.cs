using Godot;
using NexusClash.Ui.Kit;

namespace NexusClash.Ui.Dialogs.Settings;

/// <summary>A button that picks a look of the UI, with a small panel in that look on it and its name below, whatever look the UI has now.</summary>
public sealed partial class LookSample : Button
{
    private const float Inset = 7f;
    private const float NameRoom = 25f;
    private const float TitleHeight = 15f;
    private const float ButtonHeight = 13f;
    private const float Gap = 7f;
    private const float LineHeight = 2f;

    [Export] private Label _name = null!;

    private UiLook _look = null!;

    public string LookName { get; private set; } = string.Empty;

    public void Bind(string look)
    {
        LookName = look;
        _look = UiLook.Named(look);
        _name.Text = look.Capitalize();
    }

    public void ShowPicked(bool isPicked) => ThemeTypeVariation = isPicked ? UiStyles.BuildCardActiveButton : UiStyles.BuildCardButton;

    public override void _Draw()
    {
        Rect2 panel = new(Inset, Inset, Size.X - (2f * Inset), Size.Y - NameRoom - Inset);
        Paint("panel", panel);
        Paint("header", new Rect2(panel.Position, new Vector2(panel.Size.X, TitleHeight)));
        Vector2 at = panel.Position + new Vector2(Gap, TitleHeight * 0.5f);
        DrawRect(new Rect2(at, new Vector2(panel.Size.X * 0.4f, LineHeight)), _look.Colour("title"));
        DrawRect(new Rect2(at + new Vector2(0f, TitleHeight - 2f), new Vector2(panel.Size.X - (2f * Gap), LineHeight)), _look.Colour("text_muted"));
        float width = (panel.Size.X - (3f * Gap)) * 0.5f;
        Rect2 button = new(panel.Position.X + Gap, panel.End.Y - Gap - ButtonHeight, width, ButtonHeight);
        PaintButton("button", "on_button", button);
        PaintButton("button_on", "on_accent", button with { Position = button.Position + new Vector2(width + Gap, 0f) });
    }

    private void PaintButton(string surface, string ink, Rect2 rect)
    {
        Paint(surface, rect);
        DrawRect(new Rect2(rect.GetCenter() - new Vector2(rect.Size.X * 0.25f, LineHeight * 0.5f), new Vector2(rect.Size.X * 0.5f, LineHeight)), _look.Colour(ink));
    }

    private void Paint(string surface, Rect2 rect) => _look.PaintOf(surface).Draw(GetCanvasItem(), rect, UiFrameState.Normal, _look, GetViewportTransform().Scale.X);
}
