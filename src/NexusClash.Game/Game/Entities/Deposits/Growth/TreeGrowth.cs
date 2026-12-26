using Godot;

namespace NexusClash.Entities.Deposits.Growth;

/// <summary>What a tree looks like while it grows; <see cref="Grown"/> is the prop of the Deposit itself.</summary>
public enum TreeStep
{
    Grown,
    Sapling,
    SaplingPlanted,
    Young,
    HalfGrown,
}

/// <summary>The looks of a young tree, one node for each step, for a <see cref="Deposit"/> to take one from.</summary>
public sealed partial class TreeGrowth : Node3D
{
    [Export] private Node3D _sapling = null!;
    [Export] private Node3D _saplingPlanted = null!;
    [Export] private Node3D _young = null!;
    [Export] private Node3D _halfGrown = null!;

    /// <summary>Takes the look of <paramref name="step"/> out of this scene, which is then of no more use.</summary>
    public Node3D Take(TreeStep step)
    {
        Node3D look = step switch
        {
            TreeStep.SaplingPlanted => _saplingPlanted,
            TreeStep.Young => _young,
            TreeStep.HalfGrown => _halfGrown,
            _ => _sapling,
        };
        RemoveChild(look);
        look.Owner = null;
        return look;
    }
}
