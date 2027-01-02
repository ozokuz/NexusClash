using Godot;

namespace NexusClash.World.Masses;

/// <summary>Editor-authored: how a fill looks whose pieces join into one mass (<see cref="Environments.FillDefinition.IsMass"/>): columns of rock that stand close together, with veins of ore down their sides, or drifts, or heaps.</summary>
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

    /// <summary>True for drifts with soft crests and uneven banks in place of columns. They have no ore.</summary>
    [Export] public bool IsDrift { get; set; }

    /// <summary>True for drifts that are dunes: waves across <see cref="MassMesh.Wind"/> with a long rise and a steep side, which has the colour <see cref="Side"/>.</summary>
    [Export] public bool IsDune { get; set; }

    /// <summary>True for heaps of scrap with plates lying on them in place of columns. They have no ore.</summary>
    [Export] public bool IsHeap { get; set; }

    /// <summary>The colours of the plates on a heap, those that lie together from the first to the last, and of those on its rusty stretches.</summary>
    [ExportGroup("Heaps")]
    [Export] public Color[] Plates { get; set; } = [];
    [Export] public Color[] Rust { get; set; } = [];

    /// <summary>Large pieces that stick out of it further in, such as hulls: each a scene of a few meshes. They go as soon as a piece under them does.</summary>
    [Export] public PackedScene[] Hulls { get; set; } = [];

    /// <summary>How far from the middle of a hull no other stands, in metres.</summary>
    [Export] public float HullReach { get; set; } = 3.7f;

    /// <summary>Blocks that stand along its edge here and there, such as ice: each a scene of a few meshes, with its front along +Z. They go with the piece they stand on.</summary>
    [ExportGroup("Blocks")]
    [Export] public PackedScene[] Blocks { get; set; } = [];

    /// <summary>How much of the edge has them, and how far apart they stand at least, in metres.</summary>
    [Export(PropertyHint.Range, "0,1")] public float BlockShare { get; set; } = 0.5f;
    [Export] public float BlockSpacing { get; set; } = 1.6f;

    /// <summary>How large they are, as a part of their scene.</summary>
    [Export] public float BlockSize { get; set; } = 1f;

    [ExportGroup("Crystals")]
    /// <summary>What stands on it here and there, where it is wide enough.</summary>
    [Export] public PackedScene[] Crystals { get; set; } = [];

    /// <summary>How far apart they stand at least, in metres.</summary>
    [Export] public float CrystalSpacing { get; set; } = 9f;

    [Export] public Color CrystalLight { get; set; }
    [Export] public float CrystalLightEnergy { get; set; }
    [Export] public float CrystalLightReach { get; set; }
}
