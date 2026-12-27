namespace NexusClash.App;

/// <summary>How fast the camera moves, as a share of what its scene gives it, and whether the edges of the screen move it.</summary>
public sealed partial class GameSettings
{
    private readonly NumberSetting _panSpeed = new("camera_pan_speed", 1f, 0.25f, 3f);
    private readonly NumberSetting _rotateSpeed = new("camera_rotate_speed", 1f, 0.25f, 3f);
    private readonly NumberSetting _zoomSpeed = new("camera_zoom_speed", 1f, 0.25f, 3f);
    private readonly SwitchSetting _edgePanning = new("camera_edge_panning", true);

    /// <summary>For the keys and the screen edges. Dragging has no speed: the ground stays under the cursor.</summary>
    public NumberSetting PanSpeed => Loaded(_panSpeed);

    /// <summary>For the keys, and for scrolling while dragging.</summary>
    public NumberSetting RotateSpeed => Loaded(_rotateSpeed);

    public NumberSetting ZoomSpeed => Loaded(_zoomSpeed);

    public SwitchSetting EdgePanning => Loaded(_edgePanning);

    private void AddCamera()
    {
        Add(_panSpeed);
        Add(_rotateSpeed);
        Add(_zoomSpeed);
        Add(_edgePanning);
    }
}
