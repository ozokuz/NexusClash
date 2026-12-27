using Godot;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Glades;

namespace NexusClash.Glades.Parts;

/// <summary>Editor-authored pair of tags that no Glade has at once.</summary>
[GlobalClass]
public sealed partial class GladeClashDefinition : Resource
{
    [Export] public string One { get; set; } = string.Empty;
    [Export] public string Other { get; set; } = string.Empty;

    public GladeClashRecord ToRecord() => new(new DefinitionId(One), new DefinitionId(Other));
}
