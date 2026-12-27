using Godot;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Events;
using NexusClash.Simulation.Events.Contests;

namespace NexusClash.MapEvents.Contests;

/// <summary>A dam that rivals mend together, or a flood. <see cref="MendDam"/> has the rules in full.</summary>
[GlobalClass]
public sealed partial class MendDamDefinition : FieldContestDefinition
{
    [Export] public int Cracks { get; set; }

    /// <summary>How far one crack is from the next, in metres.</summary>
    [Export] public float Apart { get; set; }

    /// <summary>What mends a crack.</summary>
    [Export] public string Good { get; set; } = string.Empty;

    /// <summary>How much of it each takes.</summary>
    [Export] public int Amount { get; set; }
    [Export] public int PerTrip { get; set; }

    /// <summary>How much of it earns a Side the Renown.</summary>
    [Export] public int LeastHelp { get; set; }
    [Export] public int MendRenown { get; set; }

    /// <summary>What the lake has once the dam holds.</summary>
    [Export] public string Lake { get; set; } = string.Empty;

    /// <summary>How far the water reaches to both sides of its way, in metres.</summary>
    [Export] public float FloodRadius { get; set; }
    [Export] public int Damage { get; set; }
    [Export] public int MudSeconds { get; set; }

    /// <summary>The share of their pace that people keep in the mud.</summary>
    [Export] public float MudFactor { get; set; }

    /// <summary>What grows in the valley afterwards.</summary>
    [Export] public string Fresh { get; set; } = string.Empty;
    [Export] public int FreshCount { get; set; }

    public override ContestRules ToRecord() => new MendDam(
        Cracks, Apart, new DefinitionId(Good), Amount, PerTrip, LeastHelp, MendRenown, new DefinitionId(Lake), FloodRadius, Damage, MudSeconds, MudFactor, new DefinitionId(Fresh), FreshCount);
}
