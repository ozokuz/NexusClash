using Godot;

namespace NexusClash.World.Storm;

/// <summary>Crackles over something a strike of the coming Storm would hit, authored in strike_mark.tscn: a ring round its foot and a sign above it, paler for a Lightning Rod, which takes no harm.</summary>
public sealed partial class StrikeMark : Node3D
{
    [Export] private Node3D _ring = null!;
    [Export] private Sprite3D _sign = null!;
    [Export] private GpuParticles3D _sparks = null!;
    [Export] private Color _harmful = Colors.White;
    [Export] private Color _grounded = Colors.White;

    private double _time;

    /// <summary>True for one over something that takes no harm.</summary>
    public bool IsGrounded { get; private set; }

    /// <summary>Stands at <paramref name="foot"/> below something <paramref name="height"/> tall.</summary>
    public void Show(Vector3 foot, float height, bool isGrounded)
    {
        Position = foot;
        IsGrounded = isGrounded;
        _sign.Position = new Vector3(0f, height + 1.2f, 0f);
        _sparks.Position = new Vector3(0f, Mathf.Max(0.3f, height), 0f);
        _sign.Modulate = isGrounded ? _grounded : _harmful;
    }

    public override void _Process(double delta)
    {
        if (!Visible)
        {
            return;
        }

        _time += delta;
        _ring.Scale = Vector3.One * (1f + (0.12f * Mathf.Sin((float)_time * 5f)));
    }
}
