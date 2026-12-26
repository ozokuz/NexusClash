using Godot;
using NexusClash.Simulation.Views;

namespace NexusClash.Entities.Buildings.BoilerHouse;

/// <summary>The gauges of a Boiler House, one on each side of its roof: everyone sees how high the pressure is, the steam it lets off in the red, and the crack before it blows up.</summary>
public sealed partial class BoilerVisuals : KnowHowVisuals
{
    /// <summary>Where the needles stand without any pressure, in degrees; they go as far to the other side.</summary>
    private const float NoPressure = 126f;

    [Export] private Node3D[] _needles = [];
    [Export] private Node3D _crack = null!;
    [Export] private GpuParticles3D _steam = null!;

    /// <summary>How far the needles move in a second, in degrees.</summary>
    [Export] private float _needleSpeed = 20f;

    private float _wanted = NoPressure;

    public bool IsCracked => _crack.Visible;
    public bool IsSteaming => _steam.Emitting;

    public override void _Process(double delta)
    {
        foreach (Node3D needle in _needles)
        {
            float now = needle.RotationDegrees.Z;
            if (!Mathf.IsEqualApprox(now, _wanted))
            {
                needle.RotationDegrees = new Vector3(0f, 0f, Mathf.MoveToward(now, _wanted, _needleSpeed * (float)delta));
            }
        }
    }

    protected override void Show(BuildingView building)
    {
        if (building.KnowHow?.Pressure is not PressureView pressure)
        {
            return;
        }

        _wanted = NoPressure - (2f * NoPressure * pressure.Percent / 100f);
        _crack.Visible = pressure.HasCracked;
        _steam.Emitting = pressure.IsRed || pressure.HasCracked;
    }
}
