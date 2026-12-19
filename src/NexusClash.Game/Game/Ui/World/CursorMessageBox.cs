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

    [Export] private UiPanel _panel = null!;
    [Export] private Label _label = null!;
    [Export] private AnimationPlayer _flashPlayer = null!;
    private bool _hideWhenFlashEnds;
    private bool _layoutDirty = true;
    private ulong _lastTicksUsec;

    public UiPanel Panel => _panel;
    public Label Label => _label;
    public string Message => _label != null ? _label.Text : string.Empty;
    public bool IsVisible => _panel != null && GodotObject.IsInstanceValid(_panel) && _panel.Visible;
    public bool IsFlashing => IsVisible && _flashPlayer.IsPlaying();
    public Color CurrentColor => _panel != null ? _panel.BackgroundColor : Colors.Transparent;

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
        _lastTicksUsec = Time.GetTicksUsec();
    }

    public void Show(string message, Vector2 screenPointer)
    {
        if (string.IsNullOrEmpty(message))
        {
            Hide();
            return;
        }

        _hideWhenFlashEnds = false;
        if (!_panel.Visible)
        {
            _panel.Visible = true;
            _layoutDirty = true;
        }

        if (_label.Text != message)
        {
            _label.Text = message;
            _layoutDirty = true;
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

        _flashPlayer.Stop();
        _flashPlayer.Play(FlashAnimation);
        _flashPlayer.Seek(0.0, true);
    }

    public void Hide()
    {
        if (IsFlashing)
        {
            _hideWhenFlashEnds = true;
            return;
        }

        HideNow();
    }

    public void HideNow()
    {
        EndFlash();
        _hideWhenFlashEnds = false;
        if (_panel.Visible)
        {
            _panel.Visible = false;
        }
    }

    public override void _Process(double delta)
    {
        ulong now = Time.GetTicksUsec();
        float unscaledDt = _lastTicksUsec > 0 ? (float)((now - _lastTicksUsec) / 1_000_000.0) : (float)delta;
        _lastTicksUsec = now;
        Tick(Mathf.Clamp(unscaledDt, 0f, 0.25f));
    }

    /// <summary>Advances the flash in unscaled time, so it runs the same while paused.</summary>
    public void Tick(float unscaledDeltaTime)
    {
        if (!_flashPlayer.IsPlaying())
        {
            return;
        }

        _flashPlayer.Advance(unscaledDeltaTime);
        if (!_flashPlayer.IsPlaying() && _hideWhenFlashEnds)
        {
            HideNow();
        }
    }

    private void EndFlash()
    {
        if (!_flashPlayer.IsPlaying())
        {
            return;
        }

        // Run to the end so the animation's last keys restore the themed panel.
        _flashPlayer.Advance(_flashPlayer.CurrentAnimationLength - _flashPlayer.CurrentAnimationPosition);
    }

    public void PositionAt(Vector2 screenPointer)
    {
        Viewport vp = _panel.GetViewport();
        Vector2 screenSize = vp != null ? vp.GetVisibleRect().Size : UiKit.ReferenceResolution;
        PositionAt(screenPointer, screenSize, 1f);
    }

    public void PositionAt(Vector2 screenPointer, Vector2 screenSize, float canvasScale)
    {
        if (_layoutDirty)
        {
            _panel.RefitToContent();
            _layoutDirty = false;
        }

        float scale = canvasScale > 0f ? canvasScale : 1f;
        Vector2 area = screenSize / scale;
        Vector2 boxSize = _panel.Size;
        if (boxSize.X <= 0f || boxSize.Y <= 0f)
        {
            _panel.RefitToContent();
            boxSize = _panel.Size;
        }

        _panel.Position = TooltipService.ComputeTopLeft(screenPointer / scale, boxSize, area);
    }
}
