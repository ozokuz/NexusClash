using Godot;
using NexusClash.Simulation.Glades;
using NexusClash.Simulation.Glades.Ruins;

namespace NexusClash.Glades.Ruins;

/// <summary>Editor-authored <see cref="TurnStorms"/>, which has the rules in full.</summary>
[GlobalClass]
public sealed partial class TurnStormsDefinition : RuinDefinition
{
    [Export] public int Cells { get; set; } = 15;
    [Export] public int LongerSeconds { get; set; } = 60;
    [Export] public int BurstPercent { get; set; } = 40;

    public override RuinRecord ToRecord() => new TurnStorms(Cells, LongerSeconds, BurstPercent);
}
