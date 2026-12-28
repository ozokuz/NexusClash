using System;
using Godot;

namespace NexusClash.Ui.Hud.Panels;

/// <summary>One panel on a <see cref="PanelDesk"/>, which alone changes it.</summary>
public sealed class DeskPanel(HudPanelDefinition definition, Func<Vector2> measure)
{
    public HudPanelDefinition Definition { get; } = definition;

    /// <summary>What is remembered of it.</summary>
    public PanelState State { get; internal set; }

    /// <summary>Whether this match has it at all.</summary>
    public bool IsAvailable { get; internal set; }

    /// <summary>Whether something in it wants to be seen. Opening it answers that.</summary>
    public bool WantsAttention { get; internal set; }

    /// <summary>Whether at least its header is on the screen.</summary>
    public bool IsShown => IsAvailable && State.IsOpen;

    /// <summary>Whether its content is on the screen.</summary>
    public bool IsOpen => IsShown && !State.IsMinimised;

    /// <summary>Whether it hangs from the right edge of the window, and so grows to the left.</summary>
    public bool IsAtRight => Spot.IsRight;

    /// <summary>Where it stands now: at home or where it was dragged, or beside that where something is in the way.</summary>
    internal PanelPlace Spot { get; set; }

    /// <summary>Whether it was opened during the match, so that Escape closes it.</summary>
    internal bool IsOpenedNow { get; set; }

    internal Vector2 Size => measure();

    /// <summary>How large it was when it got its place.</summary>
    internal Vector2 PlacedSize { get; set; }

    /// <summary>How often the desk still looks whether it has its real size: texts wrap a frame or two after they are shown.</summary>
    internal int LooksLeft { get; set; }
}
