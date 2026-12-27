using System.Collections.Generic;
using Godot;

namespace NexusClash.World.Land;

/// <summary>
/// Goes under anything that is drawn flat on the ground and has to be seen, such as the lee of a Storm or the cells of a building in hand. While it is visible,
/// <see cref="LandDecoration"/> presses down what grows on its <see cref="Ground"/>.
/// </summary>
public sealed partial class GroundMark : Node3D
{
    public static readonly StringName Group = "ground_marks";

    /// <summary>The ground that is marked. Set a new list whenever it changes.</summary>
    public IReadOnlyList<TakenGround> Ground { get; set; } = [];

    public override void _EnterTree() => AddToGroup(Group);
}
