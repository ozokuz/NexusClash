using Godot;
using NexusClash.Simulation.Definitions;

namespace NexusClash.Peoples;

/// <summary>Editor-authored dry river of a people. <see cref="RiverRecord"/> has the rules in full.</summary>
[GlobalClass]
public sealed partial class RiverDefinition : Resource
{
    /// <summary>How broad it is, in metres.</summary>
    [Export] public float Width { get; set; }

    /// <summary>How far from every HQ it stays, in metres.</summary>
    [Export] public float KeepsFrom { get; set; }

    /// <summary>The first Weather cycle in whose Storm it may come back.</summary>
    [Export] public int FirstCycle { get; set; }

    /// <summary>The last one.</summary>
    [Export] public int LastCycle { get; set; }

    /// <summary>How much of their HP people lose who stand in it then, in thousandths.</summary>
    [Export] public int HarmPerMille { get; set; }

    public RiverRecord ToRecord() => new(Width, KeepsFrom, FirstCycle, LastCycle, HarmPerMille);
}
