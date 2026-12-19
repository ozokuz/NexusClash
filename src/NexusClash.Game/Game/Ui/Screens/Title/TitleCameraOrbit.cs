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
    [Export] private float degreesPerSecond = 4f;

    private Camera3D? targetCamera;
    private bool initialized;
    private Vector3 focus;
    private float distance;
    private float pitchDeg;
    private float yawDeg;
    private ulong lastTicksUsec;

    public float DegreesPerSecond
    {
        get => degreesPerSecond;
        set => degreesPerSecond = value;
    }

    public Camera3D? Camera => targetCamera;
    public Vector3 Focus { get { EnsureInitialized(); return focus; } }
    public float Distance { get { EnsureInitialized(); return distance; } }
    public float Pitch { get { EnsureInitialized(); return pitchDeg; } }
    public float Yaw { get { EnsureInitialized(); return yawDeg; } }

    public override void _Ready()
    {
        ProcessMode = ProcessModeEnum.Always;
        targetCamera ??= GetParentOrNull<Camera3D>();
        lastTicksUsec = Time.GetTicksUsec();
        EnsureInitialized();
    }

    public override void _Process(double delta)
    {
        ulong now = Time.GetTicksUsec();
        float unscaledDt = lastTicksUsec > 0 ? (float)((now - lastTicksUsec) / 1_000_000.0) : (float)delta;
        lastTicksUsec = now;
        Advance(Mathf.Clamp(unscaledDt, 0f, 0.25f));
    }

    public void Advance(float seconds)
    {
        EnsureInitialized();
        if (targetCamera == null || !GodotObject.IsInstanceValid(targetCamera))
        {
            return;
        }

        yawDeg = Mathf.PosMod(yawDeg + degreesPerSecond * seconds, 360f);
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
        if (targetCamera == null)
        {
            return;
        }

        Vector3 pos = PositionFor(focus, distance, pitchDeg, yawDeg);
        if (targetCamera.IsInsideTree())
        {
            targetCamera.LookAtFromPosition(pos, focus, Vector3.Up);
        }
        else
        {
            targetCamera.Position = pos;
            Vector3 forward = (focus - pos).Normalized();
            Vector3 right = forward.Cross(Vector3.Up).Normalized();
            Vector3 up = right.Cross(forward).Normalized();
            targetCamera.Basis = new Basis(right, up, -forward);
        }
    }

    private void EnsureInitialized()
    {
        if (initialized)
        {
            return;
        }

        targetCamera ??= GetParentOrNull<Camera3D>();
        if (targetCamera == null)
        {
            return;
        }

        initialized = true;

        Vector3 pos = targetCamera.IsInsideTree() ? targetCamera.GlobalPosition : targetCamera.Position;
        Vector3 forward = -(targetCamera.IsInsideTree() ? targetCamera.GlobalBasis.Z : targetCamera.Basis.Z);

        if (forward.Y < -0.01f)
        {
            float t = -pos.Y / forward.Y;
            focus = pos + forward * t;
            distance = t;
        }
        else
        {
            distance = 26f;
            focus = pos + forward * distance;
        }

        Vector3 fromFocus = (pos - focus).Normalized();
        pitchDeg = Mathf.RadToDeg(Mathf.Asin(Mathf.Clamp(fromFocus.Y, -1f, 1f)));
        yawDeg = Mathf.PosMod(Mathf.RadToDeg(Mathf.Atan2(fromFocus.X, fromFocus.Z)), 360f);
    }
}
