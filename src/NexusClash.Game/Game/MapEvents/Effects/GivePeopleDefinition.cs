using Godot;
using NexusClash.Simulation.Events;
using NexusClash.Simulation.Events.Effects;
using NexusClash.Simulation.Glades;

namespace NexusClash.MapEvents.Effects;

/// <summary>People come out of the Glade. <see cref="GivePeople"/> has the rules in full.</summary>
[GlobalClass]
public sealed partial class GivePeopleDefinition : EventEffectDefinition
{
    [Export] public int Count { get; set; } = 1;
    [Export] public Whose Whose { get; set; }
    [Export] public bool AreHurt { get; set; }
    [Export] public bool UntilStorm { get; set; }

    public override EventEffect ToRecord() => new GivePeople(Count, Whose, AreHurt, UntilStorm);
}
