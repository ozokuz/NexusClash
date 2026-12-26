using Godot;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Events.Contests;

namespace NexusClash.MapEvents.Contests;

/// <summary>One of the things a sealed lot can be. <see cref="LotContent"/> has it in full.</summary>
[GlobalClass]
public sealed partial class LotContentDefinition : Resource
{
    /// <summary>The Good's id.</summary>
    [Export] public string Good { get; set; } = string.Empty;

    [Export] public int Amount { get; set; }

    /// <summary>The tests that say yes to it, by their numbers.</summary>
    [Export] public int[] Signs { get; set; } = [];

    public LotContent ToRecord()
    {
        int signs = 0;
        foreach (int test in Signs)
        {
            signs |= 1 << test;
        }

        return new LotContent(new DefinitionId(Good), Amount, signs);
    }
}
