namespace NexusClash.Ui.Kit;

/// <summary>How a kit panel lays out its children.</summary>
public enum UiPanelLayout
{
    /// <summary>No layout container; the caller positions children and sizes the panel.</summary>
    None = 0,
    /// <summary>Children stack top to bottom; the panel sizes itself to them.</summary>
    Vertical = 1,
    /// <summary>Children sit left to right; the panel sizes itself to them.</summary>
    Horizontal = 2
}

/// <summary>Inner padding of a kit panel, in canvas units.</summary>
public readonly struct UiPadding
{
    public readonly int Left;
    public readonly int Right;
    public readonly int Top;
    public readonly int Bottom;

    public UiPadding(int left, int right, int top, int bottom)
    {
        Left = left;
        Right = right;
        Top = top;
        Bottom = bottom;
    }

    public UiPadding(int all) : this(all, all, all, all) { }
}

/// <summary>Options for <see cref="UiKit.Panel"/>. Defaults give a HUD panel.</summary>
public sealed class UiPanelOptions
{
    /// <summary>The PanelContainer theme variation that gives the panel its look.</summary>
    public string Variation = UiStyles.HudPanel;
    public bool RaycastTarget = true;

    public UiPanelLayout Layout = UiPanelLayout.Vertical;
    public UiPadding Padding = new(12, 12, 10, 10);
    public float Spacing = 6f;

    /// <summary>Fixed width; 0 = size the width to the content (capped by MaxWidth).</summary>
    public float Width;
    /// <summary>Upper limit for content-sized width; 0 = none. Text wraps past it.</summary>
    public float MaxWidth;
    public float MinWidth;
    /// <summary>Fixed height; 0 = size the height to the content.</summary>
    public float Height;
    public float MinHeight;
}
