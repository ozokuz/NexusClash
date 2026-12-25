using Godot;

namespace NexusClash.Heroes.Visuals;

/// <summary>What an ability leaves for a while: a disc as wide as it reaches with particles that fall or rise in it, a bomb or a swarm on a Unit, a barrel that rolls, a trap, or ground that burns along a line. One scene per ability.</summary>
public sealed partial class AbilityAreaVisual : Node3D
{
    [Export] private Node3D? _disc;
    [Export] private GpuParticles3D? _particles;
    /// <summary>What faces where the area moves, around <see cref="_roller"/>; none for one that doesn't roll.</summary>
    [Export] private Node3D? _heading;
    /// <summary>What turns about its X axis as the area moves.</summary>
    [Export] private Node3D? _roller;
    /// <summary>How thick that is from its middle, in metres.</summary>
    [Export] private float _rollerRadius = 0.3f;

    /// <summary>How long what lies along its Z axis is as it was modelled, in metres; 0 for one that isn't fitted to a length.</summary>
    [Export] private float _modelLength;

    /// <summary>What shows once something can set it off; none for what works at once.</summary>
    [Export] private Node3D? _readyMark;

    /// <summary>What circles all the time, and how fast, in turns per second; none for what doesn't.</summary>
    [Export] private Node3D? _spinner;
    [Export] private float _spinsPerSecond = 0.5f;

    private Vector3 _from;
    private Vector3 _to;
    private float _age;
    private float _seconds;

    /// <summary>How far it reaches from its middle, in metres.</summary>
    public float Radius { get; private set; }

    /// <summary>Makes it <paramref name="radius"/> metres wide from its middle. The particles' material belongs to this instance alone.</summary>
    public void Fit(float radius)
    {
        Radius = radius;
        if (_disc != null)
        {
            _disc.Scale = new Vector3(radius, 1f, radius);
        }

        if (_particles?.ProcessMaterial is ParticleProcessMaterial material)
        {
            material.EmissionRingRadius = radius;
        }
    }

    /// <summary>Lies <paramref name="length"/> metres long along <paramref name="yaw"/>, its middle where it stands.</summary>
    public void LieAlong(float yaw, float length)
    {
        Rotation = new Vector3(0f, yaw, 0f);
        Scale = new Vector3(1f, 1f, _modelLength > 0f ? length / _modelLength : 1f);
    }

    /// <summary>True unless it still takes a while until something can set it off.</summary>
    public bool IsReady { get; private set; } = true;

    public void ShowReady(bool isReady)
    {
        IsReady = isReady;
        if (_readyMark != null)
        {
            _readyMark.Visible = isReady;
        }
    }

    /// <summary>Goes to <paramref name="to"/> over the next <paramref name="seconds"/>.</summary>
    public void MoveTo(Vector3 to, float seconds)
    {
        _from = Position;
        _to = to;
        _age = 0f;
        _seconds = seconds;
    }

    /// <summary>Stands at <paramref name="at"/> from now on.</summary>
    public void PutAt(Vector3 at)
    {
        Position = _from = _to = at;
        _seconds = 0f;
    }

    public override void _Process(double delta)
    {
        _spinner?.RotateY((float)delta * _spinsPerSecond * Mathf.Tau);
        if (_seconds <= 0f)
        {
            return;
        }

        _age += (float)delta;
        Vector3 before = Position;
        Position = _from.Lerp(_to, Mathf.Min(1f, _age / _seconds));
        Vector3 way = (Position - before) with { Y = 0f };
        if (_heading != null && _roller != null && way.LengthSquared() > 1e-8f)
        {
            _heading.Rotation = new Vector3(0f, Mathf.Atan2(way.X, way.Z), 0f);
            _roller.RotateX(way.Length() / _rollerRadius);
        }

        if (_age >= _seconds)
        {
            _seconds = 0f;
        }
    }
}
