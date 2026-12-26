using Godot;
using NexusClash.Simulation.Power;
using NexusClash.Simulation.Views;

namespace NexusClash.Entities.Buildings.GreatWheel;

/// <summary>A Great Wheel has the wheel that fits what turns it: one in Water, sails in the wind or a rotor over a vent. It turns, races in a Storm, and stands behind a bar while it is locked.</summary>
public sealed partial class WheelVisuals : KnowHowVisuals
{
    /// <summary>What it is made of at each place, each with a child <c>Wheel</c> and a child <c>Lock</c>: at Water, in the wind and over a vent.</summary>
    [Export] private Node3D _water = null!;
    [Export] private Node3D _wind = null!;
    [Export] private Node3D _steam = null!;

    /// <summary>How fast it turns, in degrees each second, and how many times as fast it races.</summary>
    [Export] private float _speed = 40f;
    [Export] private float _wildFactor = 7f;

    private float _turning;

    /// <summary>What turns the one that is shown.</summary>
    public DriveSpot Spot { get; private set; } = DriveSpot.Water;

    public bool IsLocked => LockOf(PartOf(Spot)).Visible;
    public bool IsTurning => _turning > 0f;

    public override void _Process(double delta)
    {
        if (_turning > 0f)
        {
            Vector3 axis = Spot switch { DriveSpot.Wind => Vector3.Back, DriveSpot.Steam => Vector3.Up, _ => Vector3.Right };
            PartOf(Spot).GetNode<Node3D>("Wheel").RotateObjectLocal(axis, Mathf.DegToRad(_turning * (float)delta));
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
        foreach (Node3D part in new[] { _water, _wind, _steam })
        {
            part.Visible = part == PartOf(spot);
        }

        LockOf(PartOf(spot)).Visible = isLocked;
    }

    private Node3D PartOf(DriveSpot spot) => spot switch { DriveSpot.Wind => _wind, DriveSpot.Steam => _steam, _ => _water };

    private static Node3D LockOf(Node3D part) => part.GetNode<Node3D>("Lock");
}
