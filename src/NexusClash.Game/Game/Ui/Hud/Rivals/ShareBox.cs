using System;
using Godot;
using NexusClash.Match;
using NexusClash.Simulation;
using NexusClash.Ui.Kit;

namespace NexusClash.Ui.Hud.Rivals;

/// <summary>One Share in the rivals panel, authored in share_box.tscn: filled in the colour of who holds it, grey for a gentleman nobody knows, or an empty frame when it is open. A click buys it, a right-click sells it.</summary>
public sealed partial class ShareBox : Button
{
    private const float FrameWidth = 1f;
    private const float OpenAlpha = 0.6f;

    private SideId? _holder;

    /// <summary>Asked to sell the Share.</summary>
    public event Action? RightClicked;

    /// <summary>Who holds it; null when it is open.</summary>
    public SideId? Holder => _holder;

    public void ShowHolder(SideId? holder)
    {
        if (_holder != holder)
        {
            _holder = holder;
            QueueRedraw();
        }
    }

    public override void _GuiInput(InputEvent @event)
    {
        if (@event is InputEventMouseButton { ButtonIndex: MouseButton.Right, Pressed: true })
        {
            AcceptEvent();
            RightClicked?.Invoke();
        }
    }

    public override void _EnterTree() => SidePaletteResource.Default.ColoursChanged += QueueRedraw;

    public override void _ExitTree() => SidePaletteResource.Default.ColoursChanged -= QueueRedraw;

    public override void _Draw()
    {
        var box = new Rect2(Vector2.Zero, Size);
        if (_holder is SideId holder)
        {
            DrawRect(box, SidePaletteResource.Default.Of(holder).Colour);
        }

        Color frame = IsHovered() ? UiTheme.TextLight : new Color(UiTheme.TextMuted, OpenAlpha);
        if (_holder == null || IsHovered())
        {
            DrawRect(box.Grow(-FrameWidth * 0.5f), frame, filled: false, width: FrameWidth);
        }
    }
}
