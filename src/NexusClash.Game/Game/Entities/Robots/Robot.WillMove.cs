using Godot;

namespace NexusClash.Entities.Robots;

/// <summary>
/// The "will move" highlight: a ring the building placement preview shows under each of the
/// Team's Idle Robots that would step off the footprint if the building were placed there (#54).
/// View state only; the match decides who moves.
/// </summary>
public sealed partial class Robot
{
    [Export] private Node3D? _willMoveRing;

    private bool _isMarkedToMove;

    /// <summary>True while the placement preview shows this Robot will step off the footprint.</summary>
    public bool IsMarkedToMove => _isMarkedToMove;

    /// <summary>Shows or hides the "will move" ring.</summary>
    public void SetMarkedToMove(bool marked)
    {
        _isMarkedToMove = marked;
        if (_willMoveRing != null && IsInstanceValid(_willMoveRing))
        {
            _willMoveRing.Visible = marked;
        }
    }

    protected override bool KeepsOwnVisibility(Node child) => child == _willMoveRing || base.KeepsOwnVisibility(child);
}
