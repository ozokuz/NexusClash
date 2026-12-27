using Godot;
using NexusClash.Simulation.Events;
using NexusClash.Simulation.Events.Effects;
using NexusClash.Simulation.Glades;

namespace NexusClash.MapEvents.Effects;

/// <summary>Shows the winner all that another Side has, for the rest of the match. <see cref="ReadRivalBooks"/> has the rules in full.</summary>
[GlobalClass]
public sealed partial class ReadRivalBooksDefinition : EventEffectDefinition
{
    [Export] public Whose Whose { get; set; } = Whose.WinnersRival;

    public override EventEffect ToRecord() => new ReadRivalBooks(Whose);
}
