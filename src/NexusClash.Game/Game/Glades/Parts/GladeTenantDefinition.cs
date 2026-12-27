using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using NexusClash.Data;
using NexusClash.MapEvents.Effects;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Glades;

namespace NexusClash.Glades.Parts;

/// <summary>Editor-authored second danger of a Glade. <see cref="GladeTenantRecord"/> has the rules in full.</summary>
[GlobalClass]
public sealed partial class GladeTenantDefinition : GladePartDefinition
{
    /// <summary>What happens as soon as the Glade is open.</summary>
    [Export] public EventEffectDefinition[] AtOpen { get; set; } = [];

    /// <summary>Its own Choices: whoever gives one of them is rid of it.</summary>
    [Export] public GladeChoiceDefinition[] Choices { get; set; } = [];

    /// <summary>What every other Choice brings as well while it lives there.</summary>
    [Export] public EventEffectDefinition[] Bothers { get; set; } = [];

    /// <summary>See <see cref="GladeTenantRecord.GoesWithAnyAnswer"/>.</summary>
    public bool GoesWithAnyAnswer => Bothers.OfType<DirectCreaturesDefinition>().Any();

    /// <summary>How long a crew takes for every other Choice while it lives there, in hundredths.</summary>
    [Export] public int TimePercent { get; set; } = 100;

    public override IEnumerable<EventEffectDefinition> Effects => AtOpen.Concat(Bothers).Concat(Choices.SelectMany(choice => choice.Effects)).SelectMany(effect => effect.WithParts());

    public GladeTenantRecord ToRecord() => new()
    {
        Id = new DefinitionId(Id),
        Tags = AuthoredIds.ToIds(Tags),
        Value = Value,
        Weight = Weight,
        Environments = AuthoredIds.ToIds(Environments),
        AtOpen = ToEffects(AtOpen),
        Choices = [.. Array.ConvertAll(Choices, choice => choice.ToRecord())],
        Bothers = ToEffects(Bothers),
        TimePercent = TimePercent,
    };
}
