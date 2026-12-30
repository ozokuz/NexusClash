using System.Collections.Generic;
using System.Linq;
using Godot;

namespace NexusClash.Ui.Kit;

/// <summary>
/// One look of the UI (docs/ui-look.md): its named colours, its textures and how it draws each surface. Lettering, sizes, room and which part of the UI has which colour
/// and surface are the same in every look and stand in theme.tres, so another look is one more of these Resources.
/// </summary>
[Tool]
[GlobalClass]
public sealed partial class UiLook : Resource
{
    public const string BrassPath = "res://Game/Ui/Kit/Looks/brass.tres";

    private static UiLook? _shown;

    private Dictionary<string, UiPaint>? _paints;

    /// <summary>What code and the roles in theme.tres name, such as "text" or "attention".</summary>
    [Export] public Godot.Collections.Dictionary<string, Color> Colours { get; set; } = new();

    /// <summary>What the theme shows as icons, such as the handle of a slider.</summary>
    [Export] public Godot.Collections.Dictionary<string, Texture2D> Icons { get; set; } = new();

    [Export] public UiPaint[] Paints { get; set; } = [];

    /// <summary>The surfaces it draws nothing on.</summary>
    [Export] public string[] Bare { get; set; } = [];

    /// <summary>How much lighter a surface is under the mouse.</summary>
    [Export] public float HoverLight { get; set; } = 0.1f;

    /// <summary>How much darker it is while it is pressed.</summary>
    [Export] public float PressedShade { get; set; } = 0.15f;

    /// <summary>How far one that can't be used fades into <see cref="Faded"/>.</summary>
    [Export] public float DisabledFade { get; set; } = 0.55f;

    [Export] public Color Faded { get; set; } = Colors.Black;

    /// <summary>The look the UI has now. <see cref="UiTheme.Show"/> changes it.</summary>
    public static UiLook Shown
    {
        get => _shown ??= GD.Load<UiLook>(BrassPath);
        internal set => _shown = value;
    }

    /// <summary>Every surface it knows, bare ones too.</summary>
    public IEnumerable<string> Surfaces => PaintsBySurface.Keys;

    private Dictionary<string, UiPaint> PaintsBySurface => _paints ??= Paints.Concat(Bare.Select(surface => new UiPaint { Surface = surface })).ToDictionary(paint => paint.Surface);

    public Color Colour(string name) => Colours.TryGetValue(name, out Color colour) ? colour : throw new KeyNotFoundException($"The look {ResourcePath} has no colour \"{name}\".");

    /// <summary>How it draws <paramref name="surface"/>: in <paramref name="state"/> if it has a paint for that alone, and else as always, which <see cref="InState"/> then changes.</summary>
    public UiPaint PaintOf(string surface, UiFrameState state = UiFrameState.Normal)
    {
        return (state != UiFrameState.Normal && PaintsBySurface.TryGetValue($"{surface}_{state.ToString().ToLowerInvariant()}", out UiPaint? own)) || PaintsBySurface.TryGetValue(surface, out own)
            ? own
            : throw new KeyNotFoundException($"The look {ResourcePath} has no surface \"{surface}\".");
    }

    public Color InState(Color colour, UiFrameState state) => state switch
    {
        UiFrameState.Hover => colour.Lightened(HoverLight),
        UiFrameState.Pressed => colour.Darkened(PressedShade),
        UiFrameState.Disabled => new Color(colour.Lerp(Faded, DisabledFade), colour.A),
        _ => colour,
    };
}
