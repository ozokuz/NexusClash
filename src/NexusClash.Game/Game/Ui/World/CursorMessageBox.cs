using Godot;
using NexusClash.App;
using NexusClash.Ui.Kit;

namespace NexusClash.Ui.World;

/// <summary>
/// The one message box next to the cursor: the "can't place here" reason while placing
/// a building, or a refused click's reason. Flashes red on a refused click (the error_flash
/// animation authored in cursor_message_box.tscn) and is kept inside the screen using
/// TooltipService.ComputeTopLeft. A refusal shown with <see cref="FlashBriefly"/> hides by
/// itself after <see cref="RefusalHoldSeconds"/> unless something shows a message again.
/// Ported 1:1 from Unity's CursorMessageBox.
/// </summary>
public sealed partial class CursorMessageBox : Node
{
    public const string ScenePath = "res://Game/Ui/World/cursor_message_box.tscn";
    public const string FlashAnimation = "error_flash";
    public const float FlashSeconds = 0.5f;
    public const float MaxWidth = 320f;
    private const int BoxTrack = 0;
    private const int FillTrack = 1;

    /// <summary>How long a refused click's reason stays next to the cursor.</summary>
    public const float RefusalHoldSeconds = 2f;

    [Export] private UiPanel _panel = null!;
    [Export] private Label _label = null!;
    [Export] private AnimationPlayer _flashPlayer = null!;
    private bool _hideWhenFlashEnds;
    private float _hideInSeconds;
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
        _hideInSeconds = 0f;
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
        PaintFlash();
        _flashPlayer.Play(FlashAnimation);
        _flashPlayer.Seek(0.0, true);
    }

    /// <summary>The flash starts in the look's own colour and fades to that of the box.</summary>
    private void PaintFlash()
    {
        Animation flash = _flashPlayer.GetAnimation(FlashAnimation);
        Color colour = UiTheme.Palette("error_flash");
        flash.TrackSetKeyValue(FillTrack, 0, colour);
        flash.TrackSetKeyValue(FillTrack, 1, colour);
        flash.TrackSetKeyValue(FillTrack, 2, CurrentColor);
        ((StyleBoxFlat)flash.TrackGetKeyValue(BoxTrack, 0).AsGodotObject()).BorderColor = UiTheme.Alarm;
    }

    /// <summary>Flashes a refused click's reason, then hides it after <see cref="RefusalHoldSeconds"/>.</summary>
    public void FlashBriefly(string message, Vector2 screenPointer)
    {
        Flash(message, screenPointer);
        if (IsVisible)
        {
            _hideInSeconds = RefusalHoldSeconds;
        }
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
        _hideInSeconds = 0f;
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

    /// <summary>Advances the flash and a brief refusal's hold in unscaled time, so they run the same while paused.</summary>
    public void Tick(float unscaledDeltaTime)
    {
        if (_flashPlayer.IsPlaying())
        {
            _flashPlayer.Advance(unscaledDeltaTime);
            if (!_flashPlayer.IsPlaying() && _hideWhenFlashEnds)
            {
                HideNow();
                return;
            }
        }

        if (_hideInSeconds > 0f)
        {
            _hideInSeconds -= unscaledDeltaTime;
            if (_hideInSeconds <= 0f)
            {
                _hideInSeconds = 0f;
                Hide();
            }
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
