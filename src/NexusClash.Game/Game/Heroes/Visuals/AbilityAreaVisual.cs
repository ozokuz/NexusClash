using Godot;

namespace NexusClash.Heroes.Visuals;

/// <summary>What an ability leaves on the ground for a while: a disc as wide as it reaches, and particles that fall or rise in it. One scene per ability.</summary>
public sealed partial class AbilityAreaVisual : Node3D
{
    [Export] private Node3D _disc = null!;
    [Export] private GpuParticles3D _particles = null!;

    /// <summary>How far it reaches from its middle, in metres.</summary>
    public float Radius { get; private set; }

    /// <summary>Makes it <paramref name="radius"/> metres wide from its middle. The particles' material belongs to this instance alone.</summary>
    public void Fit(float radius)
    {
        Radius = radius;
        _disc.Scale = new Vector3(radius, 1f, radius);
        if (_particles.ProcessMaterial is ParticleProcessMaterial material)
        {
            material.EmissionRingRadius = radius;
        }
    }
}
