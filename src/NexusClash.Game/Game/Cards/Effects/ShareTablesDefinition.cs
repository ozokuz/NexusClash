using Godot;
using NexusClash.Simulation.Definitions;

namespace NexusClash.Cards.Effects;

/// <summary>People for whom there is no meal at home eat with any other Side.</summary>
[GlobalClass]
public sealed partial class ShareTablesDefinition : CardEffectDefinition
{
    public override CardEffect ToRecord() => new ShareTables();
}
