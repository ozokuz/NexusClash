using Godot;

namespace NexusClash.MapEvents.Contests;

/// <summary>Something that stands in open country while an event is on.</summary>
[GlobalClass]
public sealed partial class FieldLookDefinition : Resource
{
    /// <summary>For <see cref="Part"/>: it stands in the middle of the event's place, and goes by the phase of the contest.</summary>
    public const int Middle = -1;

    /// <summary>For <see cref="Part"/>: one stands at every part.</summary>
    public const int EveryPart = -2;

    /// <summary>For <see cref="Part"/>: one lies at every few metres of the way, and goes by the phase of the contest.</summary>
    public const int AlongWay = -3;

    [Export] public PackedScene? Scene { get; set; }

    /// <summary>At which part of the contest it stands, from 0, and goes by its state; or one of those above.</summary>
    [Export] public int Part { get; set; } = Middle;

    /// <summary>In which states it is there; empty for all.</summary>
    [Export] public Godot.Collections.Array<int> States { get; set; } = [];

    /// <summary>For things in the scene that come and go, by the way to them: the states in which they are there.</summary>
    [Export] public Godot.Collections.Dictionary<string, Godot.Collections.Array<int>> Nodes { get; set; } = new();

    /// <summary>True for something in the middle that looks along the way.</summary>
    [Export] public bool FacesWay { get; set; }

    /// <summary>How far from there it stands, in metres.</summary>
    [Export] public Vector3 Offset { get; set; }
}
