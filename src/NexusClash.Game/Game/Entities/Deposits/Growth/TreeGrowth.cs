using System.Collections.Generic;
using Godot;

namespace NexusClash.Entities.Deposits.Growth;

/// <summary>What a tree looks like while it grows; <see cref="Grown"/> is the model of the Deposit itself.</summary>
public enum TreeStep
{
    Grown,
    Sapling,
    SaplingPlanted,
    Young,
    HalfGrown,
}

/// <summary>Editor-authored: the looks of a young tree, one node for each step.</summary>
public sealed partial class TreeGrowth : Node3D
{
    private static readonly Dictionary<PackedScene, IReadOnlyDictionary<TreeStep, DepositShape>> _made = [];

    [Export] private Node3D _sapling = null!;
    [Export] private Node3D _saplingPlanted = null!;
    [Export] private Node3D _young = null!;
    [Export] private Node3D _halfGrown = null!;

    /// <summary>What is drawn at each step of <paramref name="growth"/>; empty without one. Each stands where its tree does, wherever the scene has it.</summary>
    internal static IReadOnlyDictionary<TreeStep, DepositShape> ShapesOf(PackedScene? growth)
    {
        if (growth == null)
        {
            return new Dictionary<TreeStep, DepositShape>();
        }

        if (!_made.TryGetValue(growth, out IReadOnlyDictionary<TreeStep, DepositShape>? shapes))
        {
            TreeGrowth library = growth.Instantiate<TreeGrowth>();
            _made[growth] = shapes = new Dictionary<TreeStep, DepositShape>
            {
                [TreeStep.Sapling] = DepositShape.Join(library._sapling, Transform3D.Identity),
                [TreeStep.SaplingPlanted] = DepositShape.Join(library._saplingPlanted, Transform3D.Identity),
                [TreeStep.Young] = DepositShape.Join(library._young, Transform3D.Identity),
                [TreeStep.HalfGrown] = DepositShape.Join(library._halfGrown, Transform3D.Identity),
            };
            library.Free();
        }

        return shapes;
    }
}
