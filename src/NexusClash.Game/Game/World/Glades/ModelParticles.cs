using Godot;
using NexusClash.App;

namespace NexusClash.World.Glades;

/// <summary>Particles that each look like a model, as the birds over a Glade do.</summary>
public sealed partial class ModelParticles : GpuParticles3D
{
    [Export] private PackedScene _model = null!;

    public override void _Ready() => DrawPass1 = ModelMeshes.Of(_model);
}
