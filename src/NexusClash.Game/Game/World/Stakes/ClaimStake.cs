using System;
using Godot;
using NexusClash.Match;
using NexusClash.Simulation.Views;

namespace NexusClash.World.Stakes;

/// <summary>One stake in the ground: a post with its Side's flag in the middle of the place and a peg at each corner. An expired one leans over.</summary>
public sealed partial class ClaimStake : Node3D
{
    [Export] private Node3D _post = null!;
    /// <summary>The peg at each corner of the place.</summary>
    [Export] private Node3D[] _pegs = [];
    /// <summary>How far in from the corners the pegs stand, in metres.</summary>
    [Export] private float _pegInset = 0.25f;
    [Export] private float _expiredLeanDegrees = 28f;

    /// <summary>The stake as the newest view has it.</summary>
    public StakeView Shown { get; private set; } = null!;

    public bool IsLeaning => _post.Rotation != Vector3.Zero;

    /// <summary>Makes this node the view of <paramref name="stake"/>.</summary>
    public void Begin(StakeView stake)
    {
        Position = stake.Position.ToGodot();
        Vector2 corner = (new Vector2(stake.Footprint.X, stake.Footprint.Y) * 0.5f) - (Vector2.One * _pegInset);
        for (int i = 0; i < _pegs.Length; i++)
        {
            _pegs[i].Position = new Vector3(i % 2 == 0 ? -corner.X : corner.X, 0f, i < 2 ? -corner.Y : corner.Y);
        }

        Material? colour = SidePaletteResource.Default.Of(stake.Side).BuildingMaterial;
        foreach (Node part in FindChildren("*SideColor*", nameof(MeshInstance3D), owned: false))
        {
            ((MeshInstance3D)part).MaterialOverride = colour;
        }

        ShowView(stake);
    }

    public void ShowView(StakeView stake)
    {
        ArgumentNullException.ThrowIfNull(stake);
        Shown = stake;
        _post.Rotation = stake.IsExpired ? new Vector3(0f, 0f, Mathf.DegToRad(_expiredLeanDegrees)) : Vector3.Zero;
    }
}
