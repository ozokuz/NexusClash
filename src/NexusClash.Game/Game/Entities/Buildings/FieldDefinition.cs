using Godot;
using NexusClash.Simulation.Definitions;

namespace NexusClash.Entities.Buildings;

/// <summary>Editor-authored field of a factory that uses the ground: its harvests tire it, and it gives less until it has rested. <see cref="FieldRecord"/> has the rule in full.</summary>
[GlobalClass]
public sealed partial class FieldDefinition : Resource
{
    /// <summary>How many cycles without a rest make it tired.</summary>
    [Export] public int CyclesUntilTired { get; set; }

    /// <summary>How long a tired field has to rest before it gives everything again.</summary>
    [Export] public float RestSeconds { get; set; }

    /// <summary>The share of each output a tired field gives, rounded down to one at least.</summary>
    [Export(PropertyHint.Range, "0,1,0.01")] public float TiredOutput { get; set; }

    public FieldRecord ToRecord() => new() { CyclesUntilTired = CyclesUntilTired, RestSeconds = RestSeconds, TiredOutput = TiredOutput };
}
