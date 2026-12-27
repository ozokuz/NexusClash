using Godot;
using NexusClash.Glades;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Events;
using NexusClash.Simulation.Events.Effects;

namespace NexusClash.MapEvents.Effects;

/// <summary>What guards the Glade goes home with the winner and holds a post there. <see cref="KeepGuardian"/> has the rules in full.</summary>
[GlobalClass]
public sealed partial class KeepGuardianDefinition : EventEffectDefinition
{
    [Export] public string Unit { get; set; } = string.Empty;

    /// <summary>What it eats every <see cref="MealSeconds"/>; empty for one that lives on <see cref="Power"/>.</summary>
    [Export] public GladePriceDefinition? Meal { get; set; }
    [Export] public int MealSeconds { get; set; }
    [Export] public int Power { get; set; }

    /// <summary>How near one may come to its post before it attacks, and how far it follows, in metres.</summary>
    [Export] public float Radius { get; set; } = 9f;
    [Export] public float Reach { get; set; } = 14f;

    public override EventEffect ToRecord() => new KeepGuardian(new DefinitionId(Unit), MealSeconds, Power, Radius, Reach) { Meal = Meal?.ToRecord() };
}
