using Godot;
using NexusClash.Simulation.Definitions;

namespace NexusClash.Match;

/// <summary>What partners on a Team can do for each other in a Match mode with an economy. <see cref="PartnersRecord"/> has the rules in full.</summary>
[GlobalClass]
public sealed partial class PartnersDefinition : Resource
{
    /// <summary>What is lost of Credits that go to a partner, in thousandths.</summary>
    [Export(PropertyHint.Range, "0,1000,1")] public int SendFeePerMille { get; set; }

    public PartnersRecord ToRecord() => new() { SendFeePerMille = SendFeePerMille };
}
