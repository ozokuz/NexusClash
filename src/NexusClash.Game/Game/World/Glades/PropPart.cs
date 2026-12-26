using Godot;

namespace NexusClash.World.Glades;

/// <summary>Editor-authored: when a part of what stands in a Glade (<see cref="PartsProp"/>) is there.</summary>
[GlobalClass]
public sealed partial class PropPart : Resource
{
    /// <summary>What stands for the end of the clock among the names below, and for any answer. "feed:2" is the second time somebody chose "feed".</summary>
    public const string ClockName = "clock";
    public const string AnswerName = "answer";

    /// <summary>The node, seen from the prop.</summary>
    [Export] public NodePath Path { get; set; } = new();

    /// <summary>Only there once one of these was chosen; empty for from the start.</summary>
    [Export] public string[] From { get; set; } = [];

    /// <summary>Gone once one of these was chosen.</summary>
    [Export] public string[] Until { get; set; } = [];
}
