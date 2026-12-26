using Godot;
using NexusClash.Simulation.Power;
using NexusClash.Simulation.Views;

namespace NexusClash.Entities.Buildings.GreatWheel;

/// <summary>A Great Wheel has the wheel that fits what turns it: one in Water, sails in the wind or a rotor over a vent. It turns, races in a Storm, and stands behind a bar while it is locked.</summary>
public sealed partial class WheelVisuals : KnowHowVisuals
{
    /// <summary>What it is made of at each place, with what turns there and the bar that locks it: at Water, in the wind and over a vent.</summary>
    [Export] private Node3D[] _parts = [];
    [Export] private Node3D[] _wheels = [];
    [Export] private Node3D[] _locks = [];

    /// <summary>How fast it turns, in degrees each second, and how many times as fast it races.</summary>
    [Export] private float _speed = 40f;
    [Export] private float _wildFactor = 7f;

    private float _turning;

    /// <summary>What turns the one that is shown.</summary>
    public DriveSpot Spot { get; private set; } = DriveSpot.Water;

    public bool IsLocked => _locks[PlaceOf(Spot)].Visible;
    public bool IsTurning => _turning > 0f;

    public override void _Process(double delta)
    {
        if (_turning > 0f)
        {
            Vector3 axis = Spot switch { DriveSpot.Wind => Vector3.Back, DriveSpot.Steam => Vector3.Up, _ => Vector3.Right };
            _wheels[PlaceOf(Spot)].RotateObjectLocal(axis, Mathf.DegToRad(_turning * (float)delta));
        }
    }

    protected override void Show(BuildingView building)
    {
        if (building.KnowHow is KnowHowView shown)
        {
            ShowAs(shown.Spot, shown.IsLocked, shown.RunsWild);
        }
    }

    /// <summary>Shows the one for <paramref name="spot"/>.</summary>
    public void ShowAs(DriveSpot spot, bool isLocked, bool runsWild)
    {
        Spot = spot;
        _turning = isLocked ? 0f : runsWild ? _speed * _wildFactor : _speed;
        for (int place = 0; place < _parts.Length; place++)
        {
            _parts[place].Visible = place == PlaceOf(spot);
        }

        _locks[PlaceOf(spot)].Visible = isLocked;
    }

    private static int PlaceOf(DriveSpot spot) => spot switch { DriveSpot.Wind => 1, DriveSpot.Steam => 2, _ => 0 };
}
