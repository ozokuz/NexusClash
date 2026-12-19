using Godot;
using NexusClash.App;
using NexusClash.Ui.Kit;

namespace NexusClash.Ui.World;

/// <summary>
/// The one message box next to the cursor: the "can't place here" reason while placing
/// a building. Flashes red on a refused click (the error_flash animation authored in
/// cursor_message_box.tscn) and stays on screen using TooltipService.ComputeTopLeft.
/// Ported 1:1 from Unity's CursorMessageBox.
/// </summary>
public sealed partial class CursorMessageBox : Node
{
    public const string ScenePath = "res://Game/Ui/World/cursor_message_box.tscn";
    public const string FlashAnimation = "error_flash";
    public const float FlashSeconds = 0.5f;
    public const float MaxWidth = 320f;

    [Export] private UiPanel panel = null!;
    [Export] private Label label = null!;
    [Export] private AnimationPlayer flashPlayer = null!;
    private bool hideWhenFlashEnds;
    private bool layoutDirty = true;
    private ulong lastTicksUsec;

    public UiPanel Panel => panel;
    public Label Label => label;
    public string Message => label != null ? label.Text : string.Empty;
    public bool IsVisible => panel != null && GodotObject.IsInstanceValid(panel) && panel.Visible;
    public bool IsFlashing => IsVisible && flashPlayer.IsPlaying();
    public Color CurrentColor => panel != null ? panel.BackgroundColor : Colors.Transparent;

    /// <summary>Adds the authored cursor message box (cursor_message_box.tscn), hidden.</summary>
    public static CursorMessageBox Create(Node parent, string name = "CursorMessage")
    {
        UiPanel panel = ResourceCache.Load<PackedScene>(ScenePath).Instantiate<UiPanel>();
        panel.Name = name;
        panel.Visible = false;
        parent.AddChild(panel);
        return panel.GetNode<CursorMessageBox>("%CursorMessageLogic");
    }

    public override void _Ready()
    {
        lastTicksUsec = Time.GetTicksUsec();
    }

    public void Show(string message, Vector2 screenPointer)
    {
        if (string.IsNullOrEmpty(message))
        {
            Hide();
            return;
        }

        hideWhenFlashEnds = false;
        if (!panel.Visible)
        {
            panel.Visible = true;
            layoutDirty = true;
        }

        if (label.Text != message)
        {
            label.Text = message;
            layoutDirty = true;
        }

        PositionAt(screenPointer);
    }

    /// <summary>Shows the message and (re)starts the authored error flash animation.</summary>
    public void Flash(string message, Vector2 screenPointer)
    {
        Show(message, screenPointer);
        if (!IsVisible)
        {
            return;
        }

        flashPlayer.Stop();
        flashPlayer.Play(FlashAnimation);
        flashPlayer.Seek(0.0, true);
    }

    public void Hide()
    {
        if (IsFlashing)
        {
            hideWhenFlashEnds = true;
            return;
        }

        HideNow();
    }

    public void HideNow()
    {
        EndFlash();
        hideWhenFlashEnds = false;
        if (panel.Visible)
        {
            panel.Visible = false;
        }
    }

    public override void _Process(double delta)
    {
        ulong now = Time.GetTicksUsec();
        float unscaledDt = lastTicksUsec > 0 ? (float)((now - lastTicksUsec) / 1_000_000.0) : (float)delta;
        lastTicksUsec = now;
        Tick(Mathf.Clamp(unscaledDt, 0f, 0.25f));
    }

    /// <summary>Advances the flash in unscaled time, so it runs the same while paused.</summary>
    public void Tick(float unscaledDeltaTime)
    {
        if (!flashPlayer.IsPlaying())
        {
            return;
        }

        flashPlayer.Advance(unscaledDeltaTime);
        if (!flashPlayer.IsPlaying() && hideWhenFlashEnds)
        {
            HideNow();
        }
    }

    private void EndFlash()
    {
        if (!flashPlayer.IsPlaying())
        {
            return;
        }

        // Run to the end so the animation's last keys restore the themed panel.
        flashPlayer.Advance(flashPlayer.CurrentAnimationLength - flashPlayer.CurrentAnimationPosition);
    }

    public void PositionAt(Vector2 screenPointer)
    {
        Viewport vp = panel.GetViewport();
        Vector2 screenSize = vp != null ? vp.GetVisibleRect().Size : UiKit.ReferenceResolution;
        PositionAt(screenPointer, screenSize, 1f);
    }

    public void PositionAt(Vector2 screenPointer, Vector2 screenSize, float canvasScale)
    {
        if (layoutDirty)
        {
            panel.RefitToContent();
            layoutDirty = false;
        }

        float scale = canvasScale > 0f ? canvasScale : 1f;
        Vector2 area = screenSize / scale;
        Vector2 boxSize = panel.Size;
        if (boxSize.X <= 0f || boxSize.Y <= 0f)
        {
            panel.RefitToContent();
            boxSize = panel.Size;
        }

        panel.Position = TooltipService.ComputeTopLeft(screenPointer / scale, boxSize, area);
    }
}
