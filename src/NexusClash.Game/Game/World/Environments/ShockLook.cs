using Godot;

namespace NexusClash.World.Environments;

/// <summary>What a shock or a phase of the Weather cycle does to the light and the air of the Map while it lasts, at its hardest. It changes nothing of how a match plays.</summary>
[GlobalClass]
public sealed partial class ShockLook : Resource
{
    [Export] public Color SunColor { get; set; } = Colors.White;

    /// <summary>How bright the sun is, as a share of its usual strength.</summary>
    [Export] public float SunShare { get; set; } = 1f;

    /// <summary>How bright the shade is, as a share of its usual strength.</summary>
    [Export] public float AmbientShare { get; set; } = 1f;

    /// <summary>What colour the shade takes on, by its alpha how much of it; clear for the usual.</summary>
    [Export] public Color ShadeColor { get; set; } = Colors.Transparent;

    /// <summary>True when the edges of shadows are hard.</summary>
    [Export] public bool HasSharpShade { get; set; }

    /// <summary>How much the sun flickers, as a share of its strength.</summary>
    [Export] public float Flicker { get; set; }

    /// <summary>What falls or flies through the air. Its origin is on the ground in the middle of the picture, and every <see cref="GpuParticles3D"/> in it thins out for a mild shock.</summary>
    [Export] public PackedScene? Weather { get; set; }
}
