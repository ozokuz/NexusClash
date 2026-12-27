using Godot;
using NexusClash.Simulation.Glades;
using NexusClash.Simulation.Glades.Ruins;

namespace NexusClash.Glades.Ruins;

/// <summary>Editor-authored <see cref="TurnStorms"/>, which has the rules in full.</summary>
[GlobalClass]
public sealed partial class TurnStormsDefinition : RuinDefinition
{
    [Export] public int Cells { get; set; }
    [Export] public int LongerSeconds { get; set; }
    [Export] public int BurstPercent { get; set; }

    public override RuinRecord ToRecord() => new TurnStorms(Cells, LongerSeconds, BurstPercent);
}
