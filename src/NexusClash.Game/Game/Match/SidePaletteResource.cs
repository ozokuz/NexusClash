using System;
using Godot;
using NexusClash.Simulation;

namespace NexusClash.Match;

/// <summary>
/// The look of every Side, in Seat order (Cyan, Orange, Lime, Magenta), authored in
/// side_palette.tres (ADR 0006), and that of what belongs to no Side. Units, buildings, tracers and Match setup all read it.
/// </summary>
[GlobalClass]
public sealed partial class SidePaletteResource : Resource
{
    private const string DefaultPath = "res://Game/Match/side_palette.tres";
    private static SidePaletteResource? _cachedDefault;

    /// <summary>The ones the Sides have now.</summary>
    public SideColours Colours { get; private set; }

    /// <summary>Raised once the Sides have other colours, for whoever drew them and won't again by itself.</summary>
    public event Action? ColoursChanged;

    /// <summary>Each Side's look, in Seat order.</summary>
    [Export] public SideLookDefinition[] Sides { get; set; } = [];

    /// <summary>How what is neutral looks: a grey no Side has.</summary>
    [Export] public SideLookDefinition Neutral { get; set; } = new();

    /// <summary>The palette authored in side_palette.tres.</summary>
    public static SidePaletteResource Default => _cachedDefault ??= ResourceLoader.Load<SidePaletteResource>(DefaultPath)
        ?? throw new InvalidOperationException($"Failed to load SidePaletteResource at {DefaultPath}.");

    /// <summary>How <paramref name="side"/> looks.</summary>
    public SideLookDefinition Of(SideId side) => side == SideId.Neutral ? Neutral : Sides[(int)side];

    /// <summary>Gives the Sides other colours, in a running match too.</summary>
    public void Use(SideColours colours)
    {
        if (colours == Colours)
        {
            return;
        }

        Colours = colours;
        foreach (SideLookDefinition look in Sides)
        {
            look.Use(colours);
        }

        Neutral.Use(colours);
        ColoursChanged?.Invoke();
    }
}
