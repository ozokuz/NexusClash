using System;
using System.Collections.Generic;
using Godot;
using NexusClash.Data;
using NexusClash.MapEvents.Effects;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Events.Effects;
using NexusClash.Simulation.Glades;

namespace NexusClash.Glades.Parts;

/// <summary>Editor-authored Deposits that lie open in a Glade from the start. <see cref="GladeGroundRecord"/> has the rules in full.</summary>
[GlobalClass]
public sealed partial class GladeGroundDefinition : GladePartDefinition
{
    [Export] public OpenDepositDefinition[] Deposits { get; set; } = [];

    public override IEnumerable<EventEffectDefinition> Effects => Deposits;

    public GladeGroundRecord ToRecord() => new()
    {
        Id = new DefinitionId(Id),
        Tags = AuthoredIds.ToIds(Tags),
        Value = Value,
        Weight = Weight,
        Environments = AuthoredIds.ToIds(Environments),
        Deposits = [.. Array.ConvertAll(Deposits, deposit => (OpenDeposit)deposit.ToRecord())],
    };
}
