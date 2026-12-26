using Godot;
using NexusClash.Match;
using NexusClash.Simulation;
using NexusClash.Simulation.Views;

namespace NexusClash.Entities.Buildings.RoadGate;

/// <summary>A Road Gate lowers its beam while it keeps enemies out, with a red lamp for them to see, and lifts it for as long as one of its own or a friend goes through.</summary>
public sealed partial class GateVisuals : PostVisuals
{
    [Export] private Node3D _beam = null!;
    [Export] private Node3D _lampShut = null!;
    [Export] private Node3D _lampOpen = null!;

    /// <summary>How far the beam is up when it is open, in degrees.</summary>
    [Export] private float _openDegrees = 80f;

    /// <summary>How near one who may pass has to be for the beam to go up, in metres.</summary>
    [Export] private float _liftRange = 1.8f;

    private float _openShare;

    /// <summary>True while enemies don't get through.</summary>
    public bool IsShut { get; private set; } = true;

    /// <summary>True while the beam is up or on its way up.</summary>
    public bool IsLifted { get; private set; }

    protected override void Show(PostView post, BuildingView building, MatchView view)
    {
        IsShut = post.IsShut;
        (_lampShut.Visible, _lampOpen.Visible) = (IsShut, !IsShut);
        IsLifted = !IsShut || HasFriendInIt(building, view);
    }

    public override void _Process(double delta)
    {
        _openShare = Mathf.MoveToward(_openShare, IsLifted ? 1f : 0f, (float)delta * 2.5f);
        _beam.RotationDegrees = _beam.RotationDegrees with { Z = _openDegrees * _openShare };
    }

    private bool HasFriendInIt(BuildingView gate, MatchView view)
    {
        float range = _liftRange * _liftRange;
        foreach (UnitView unit in view.Units)
        {
            if (System.Numerics.Vector3.DistanceSquared(unit.Position, gate.Position) <= range && IsFriend(unit.Side, gate.Side))
            {
                return true;
            }
        }

        foreach (CartView cart in view.Carts?.Carts ?? [])
        {
            if (System.Numerics.Vector3.DistanceSquared(cart.Position, gate.Position) <= range && IsFriend(cart.Side, gate.Side))
            {
                return true;
            }
        }

        return false;
    }

    private bool IsFriend(SideId side, SideId gate) => side == SideId.Neutral || MatchController.AreAllied(Match, side, gate);
}
