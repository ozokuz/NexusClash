using Godot;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Glades;
using NexusClash.Simulation.Glades.Ruins;

namespace NexusClash.Glades.Ruins;

/// <summary>Editor-authored <see cref="Rebuilt"/>, which has the rules in full.</summary>
[GlobalClass]
public sealed partial class RebuiltDefinition : RuinDefinition
{
    [Export] public GladeDanger Danger { get; set; } = GladeDanger.Quiet;
    [Export] public int TakenPercent { get; set; } = 30;

    public override RuinRecord ToRecord() => new Rebuilt(Danger, TakenPercent);
}
