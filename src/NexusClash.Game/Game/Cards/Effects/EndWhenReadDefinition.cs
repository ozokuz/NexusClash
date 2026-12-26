using Godot;
using NexusClash.Simulation.Definitions;

namespace NexusClash.Cards.Effects;

/// <summary>Somebody who stands at the card's target for long enough ends it. <see cref="EndWhenRead"/> has the rules in full.</summary>
[GlobalClass]
public sealed partial class EndWhenReadDefinition : CardEffectDefinition
{
    /// <summary>How long a Worker needs, in seconds.</summary>
    [Export] public int WorkerSeconds { get; set; }

    /// <summary>How long a Hero needs, in seconds.</summary>
    [Export] public int HeroSeconds { get; set; }

    /// <summary>How near they have to be, in metres.</summary>
    [Export] public float Within { get; set; }

    public override CardEffect ToRecord() => new EndWhenRead(WorkerSeconds, HeroSeconds, Within);
}
