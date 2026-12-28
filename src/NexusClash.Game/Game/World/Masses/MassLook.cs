using Godot;

namespace NexusClash.World.Masses;

/// <summary>Editor-authored: how a fill looks whose pieces join into one mass (<see cref="Environments.FillDefinition.IsMass"/>): columns of rock that stand close together, with veins of ore down their sides.</summary>
[GlobalClass]
public sealed partial class MassLook : Resource
{
    [Export] public Color Side { get; set; }
    [Export] public Color Top { get; set; }

    /// <summary>The sides that show where somebody took a piece out.</summary>
    [Export] public Color Fresh { get; set; }

    [Export] public Color Ore { get; set; }

    /// <summary>The colour of its area on the Minimap and in the preview of a Map.</summary>
    [Export] public Color MapColour { get; set; }

    /// <summary>Draws the columns and the ore. It writes to the stencil as every Deposit does, so that Units shine through.</summary>
    [Export] public Material? Material { get; set; }

    /// <summary>What stands on it here and there, where it is wide enough.</summary>
    [Export] public PackedScene[] Crystals { get; set; } = [];

    /// <summary>How far apart they stand at least, in metres.</summary>
    [Export] public float CrystalSpacing { get; set; } = 9f;

    [Export] public Color CrystalLight { get; set; }
    [Export] public float CrystalLightEnergy { get; set; }
    [Export] public float CrystalLightReach { get; set; }
}
