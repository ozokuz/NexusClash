using System.Linq;
using Godot;
using NexusClash.Simulation.Events.Effects;
using NexusClash.Simulation.Events;

namespace NexusClash.MapEvents.Effects;

/// <summary>Pays for each crate by when it came. <see cref="PayPerCrate"/> has the rules in full.</summary>
[GlobalClass]
public sealed partial class PayPerCrateDefinition : EventEffectDefinition
{
    /// <summary>How many crates each step has.</summary>
    [Export] public int[] Crates { get; set; } = [];

    /// <summary>What each crate of that step pays, in thousandths of its price.</summary>
    [Export] public int[] PerMille { get; set; } = [];

    public override EventEffect ToRecord() => new PayPerCrate([.. Crates.Zip(PerMille, (crates, perMille) => new CrateStep(crates, perMille))]);
}
