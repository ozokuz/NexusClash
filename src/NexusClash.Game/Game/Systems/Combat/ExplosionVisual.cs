using Godot;

namespace NexusClash.Systems.Combat;

/// <summary>One explosion, authored in explosion.tscn: a ball that swells to as far as it hurt and fades, with debris. It lasts a moment and frees itself.</summary>
public sealed partial class ExplosionVisual : Node3D
{
    [Export] private MeshInstance3D _ball = null!;
    [Export] private GpuParticles3D _debris = null!;
    [Export] private float _swellSeconds = 0.45f;
    [Export] private float _seconds = 1.2f;

    private float _age;

    /// <summary>How far from its middle it reached, in metres.</summary>
    public float Reach { get; private set; }

    public void Begin(float reach)
    {
        Reach = reach;
        _ball.Scale = Vector3.One * 0.1f;
        _debris.Emitting = true;
    }

    public override void _Process(double delta)
    {
        _age += (float)delta;
        float share = Mathf.Min(1f, _age / _swellSeconds);
        _ball.Scale = Vector3.One * (Reach * Mathf.Max(0.1f, Mathf.Sqrt(share)));
        _ball.Transparency = share;
        if (_age >= _seconds)
        {
            QueueFree();
        }
    }
}
