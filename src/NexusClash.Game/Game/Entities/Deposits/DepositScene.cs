using System.Collections.Generic;
using System.Linq;
using Godot;
using NexusClash.Entities.Deposits.Growth;

namespace NexusClash.Entities.Deposits;

/// <summary>
/// Editor-authored: what the Deposits of a Good look like. No Deposit is a node of this scene: <see cref="DepositLook"/> takes its models out of it once, and <see cref="DepositBatches"/> draws them all.
/// </summary>
public sealed partial class DepositScene : Node3D
{
    /// <summary>The width and depth its models are drawn at when they are drawn at their own size here.</summary>
    [Export] private Vector2 _footprintSize = new(2f, 2f);

    /// <summary>The room at its foot that a click takes for it, whatever shape the model has there.</summary>
    [Export] private Vector3 _foot = new(2f, 2f, 2f);

    /// <summary>What it looks like while it is young; none for a Good that doesn't grow up.</summary>
    [Export] private PackedScene? _growth;

    /// <summary>From how much of its Yield on a young one looks like the second and the third step, not like a sapling.</summary>
    [Export] private Vector2 _growthSteps = new(0.17f, 0.25f);

    /// <summary>Models to take the place of the node Model, at its size, so that trees next to each other differ; none to keep that one.</summary>
    [Export] private PackedScene[] _otherModels = [];

    /// <summary>What each of <see cref="_otherModels"/> looks like while it is young, in place of <see cref="_growth"/>; none to keep that one.</summary>
    [Export] private PackedScene[] _otherGrowths = [];

    /// <summary>What stays where a Deep Pit fell in on it.</summary>
    [Export] private PackedScene? _fallenIn;

    public Vector2 FootprintSize => _footprintSize;
    public Vector3 Foot => _foot;
    public Vector2 GrowthSteps => _growthSteps;
    public PackedScene? FallenIn => _fallenIn;

    /// <summary>Each of the ways one can look.</summary>
    internal IEnumerable<DepositVariant> Variants()
    {
        Node3D model = GetNode<Node3D>("%Model");
        if (_otherModels.Length == 0)
        {
            return [new DepositVariant(DepositShape.Join(model, model.Transform), TreeGrowth.ShapesOf(_growth))];
        }

        return _otherModels.Select((other, i) =>
        {
            Node3D made = other.Instantiate<Node3D>();
            DepositVariant variant = new(DepositShape.Join(made, model.Transform), TreeGrowth.ShapesOf(i < _otherGrowths.Length ? _otherGrowths[i] : _growth));
            made.Free();
            return variant;
        });
    }
}
