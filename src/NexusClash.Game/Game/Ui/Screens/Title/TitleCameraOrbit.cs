using Godot;

namespace NexusClash.Ui.Screens.Title;

/// <summary>
/// Slowly orbits the title-scene camera around the point it looks at on the
/// ground, keeping its pitch and distance. Only the camera moves; nothing in the
/// world changes. Uses unscaled time so it keeps turning whatever the time scale.
/// Authored as a child of the camera it turns in title_scene.tscn.
/// </summary>
public sealed partial class TitleCameraOrbit : Node
{
    [Export] private float _degreesPerSecond = 4f;

    private Camera3D? _targetCamera;
    private bool _initialized;
    private Vector3 _focus;
    private float _distance;
    private float _pitchDeg;
    private float _yawDeg;
    private ulong _lastTicksUsec;

    public float DegreesPerSecond
    {
        get => _degreesPerSecond;
        set => _degreesPerSecond = value;
    }

    public Camera3D? Camera => _targetCamera;
    public Vector3 Focus { get { EnsureInitialized(); return _focus; } }
    public float Distance { get { EnsureInitialized(); return _distance; } }
    public float Pitch { get { EnsureInitialized(); return _pitchDeg; } }
    public float Yaw { get { EnsureInitialized(); return _yawDeg; } }

    public override void _Ready()
    {
        ProcessMode = ProcessModeEnum.Always;
        _targetCamera ??= GetParentOrNull<Camera3D>();
        _lastTicksUsec = Time.GetTicksUsec();
        EnsureInitialized();
    }

    public override void _Process(double delta)
    {
        ulong now = Time.GetTicksUsec();
        float unscaledDt = _lastTicksUsec > 0 ? (float)((now - _lastTicksUsec) / 1_000_000.0) : (float)delta;
        _lastTicksUsec = now;
        Advance(Mathf.Clamp(unscaledDt, 0f, 0.25f));
    }

    public void Advance(float seconds)
    {
        EnsureInitialized();
        if (_targetCamera == null || !GodotObject.IsInstanceValid(_targetCamera))
        {
            return;
        }

        _yawDeg = Mathf.PosMod(_yawDeg + _degreesPerSecond * seconds, 360f);
        Apply();
    }

    public static Vector3 PositionFor(Vector3 focusPoint, float orbitDistance, float pitchDegrees, float yawDegrees)
    {
        float pitchRad = Mathf.DegToRad(pitchDegrees);
        float yawRad = Mathf.DegToRad(yawDegrees);
        Vector3 offset = new(
            Mathf.Sin(yawRad) * Mathf.Cos(pitchRad),
            Mathf.Sin(pitchRad),
            Mathf.Cos(yawRad) * Mathf.Cos(pitchRad));
        return focusPoint + offset * orbitDistance;
    }

    private void Apply()
    {
        if (_targetCamera == null)
        {
            return;
        }

        Vector3 pos = PositionFor(_focus, _distance, _pitchDeg, _yawDeg);
        if (_targetCamera.IsInsideTree())
        {
            _targetCamera.LookAtFromPosition(pos, _focus, Vector3.Up);
        }
        else
        {
            _targetCamera.Position = pos;
            Vector3 forward = (_focus - pos).Normalized();
            Vector3 right = forward.Cross(Vector3.Up).Normalized();
            Vector3 up = right.Cross(forward).Normalized();
            _targetCamera.Basis = new Basis(right, up, -forward);
        }
    }

    private void EnsureInitialized()
    {
        if (_initialized)
        {
            return;
        }

        _targetCamera ??= GetParentOrNull<Camera3D>();
        if (_targetCamera == null)
        {
            return;
        }

        _initialized = true;

        Vector3 pos = _targetCamera.IsInsideTree() ? _targetCamera.GlobalPosition : _targetCamera.Position;
        Vector3 forward = -(_targetCamera.IsInsideTree() ? _targetCamera.GlobalBasis.Z : _targetCamera.Basis.Z);

        if (forward.Y < -0.01f)
        {
            float t = -pos.Y / forward.Y;
            _focus = pos + forward * t;
            _distance = t;
        }
        else
        {
            _distance = 26f;
            _focus = pos + forward * _distance;
        }

        Vector3 fromFocus = (pos - _focus).Normalized();
        _pitchDeg = Mathf.RadToDeg(Mathf.Asin(Mathf.Clamp(fromFocus.Y, -1f, 1f)));
        _yawDeg = Mathf.PosMod(Mathf.RadToDeg(Mathf.Atan2(fromFocus.X, fromFocus.Z)), 360f);
    }
}
