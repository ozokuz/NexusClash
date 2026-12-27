using System.Collections.Generic;
using System.Linq;
using Godot;
using NexusClash.Data;
using NexusClash.MapEvents.Effects;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Glades;

namespace NexusClash.Glades.Parts;

/// <summary>Editor-authored extra that comes with every Choice of a Glade. <see cref="GladePrizeRecord"/> has the rules in full.</summary>
[GlobalClass]
public sealed partial class GladePrizeDefinition : GladePartDefinition
{
    [Export] public EventEffectDefinition[] Gives { get; set; } = [];

    public override IEnumerable<EventEffectDefinition> Effects => Gives.SelectMany(effect => effect.WithParts());

    public GladePrizeRecord ToRecord() => new()
    {
        Id = new DefinitionId(Id),
        Tags = AuthoredIds.ToIds(Tags),
        Value = Value,
        Weight = Weight,
        Environments = AuthoredIds.ToIds(Environments),
        Gives = ToEffects(Gives),
    };
}
