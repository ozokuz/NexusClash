using System;
using Godot;
using NexusClash.Data;
using NexusClash.Simulation.Glades;

namespace NexusClash.Glades.Parts;

/// <summary>Editor-authored sign that something is different in a Glade, and the tags of what can be. It never says which of them it is.</summary>
[GlobalClass]
public sealed partial class GladeHintDefinition : Resource
{
    [Export] public GladeSignDefinition? Sign { get; set; }
    [Export] public string[] Tags { get; set; } = [];

    public GladeHintRecord ToRecord() => new(Sign?.ToRecord() ?? throw new InvalidOperationException("A hint of a Glade has no Sign."), AuthoredIds.ToIds(Tags));
}
