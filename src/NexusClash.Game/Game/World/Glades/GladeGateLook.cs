using Godot;

namespace NexusClash.World.Glades;

/// <summary>The gate in the Cover of a Glade: two leaves that swing inwards.</summary>
public sealed partial class GladeGateLook : Node3D
{
    private const float SwingSeconds = 0.6f;
    private const float OpenAngle = 1.75f;

    [Export] private Node3D _left = null!;
    [Export] private Node3D _right = null!;

    private bool? _isOpen;

    public void Show(bool isOpen)
    {
        if (_isOpen == isOpen)
        {
            return;
        }

        float angle = isOpen ? OpenAngle : 0f;
        if (_isOpen == null)
        {
            (_left.Rotation, _right.Rotation) = (new Vector3(0f, angle, 0f), new Vector3(0f, -angle, 0f));
        }
        else
        {
            Tween swing = CreateTween().SetParallel();
            swing.TweenProperty(_left, "rotation:y", angle, SwingSeconds);
            swing.TweenProperty(_right, "rotation:y", -angle, SwingSeconds);
        }

        _isOpen = isOpen;
    }
}
