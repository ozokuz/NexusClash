using Godot;
using NexusClash.Match;
using NexusClash.Simulation.Views;

namespace NexusClash.World.Glades;

/// <summary>What stands in the middle of an open Glade (<see cref="NexusClash.Glades.GladeDefinition.Prop"/>).</summary>
public abstract partial class GladeProp : Node3D
{
    /// <summary>Shows how <paramref name="glade"/> is, as the viewer knows it.</summary>
    public abstract void Show(GladeView glade, MatchController match);
}
