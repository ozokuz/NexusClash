using Godot;
using NexusClash.Simulation.Definitions;

namespace NexusClash.Research;

/// <summary>One test that can be made at a Testing Range. <see cref="TestRecord"/> has it in full.</summary>
[GlobalClass]
public sealed partial class TestDefinition : Resource
{
    /// <summary>The id of the Good that is used up.</summary>
    [Export] public string Good { get; set; } = string.Empty;

    [Export] public int Amount { get; set; }
    [Export] public int Seconds { get; set; }
    [Export] public int Knowledge { get; set; }

    public TestRecord ToRecord() => new(new DefinitionId(Good), Amount, Seconds, Knowledge);
}
