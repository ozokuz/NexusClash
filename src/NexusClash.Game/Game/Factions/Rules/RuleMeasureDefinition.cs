using Godot;
using NexusClash.Simulation.Views;

namespace NexusClash.Factions.Rules;

/// <summary>The words for one number a rule counts.</summary>
[GlobalClass]
public sealed partial class RuleMeasureDefinition : Resource
{
    [Export] public string Id { get; set; } = string.Empty;

    /// <summary>The number in words, with "{amount}" and "{goal}" for the numbers: "{amount}/{goal} buildings destroyed".</summary>
    [Export] public string Text { get; set; } = "{amount}/{goal}";

    public string Format(RuleMeasure measure) =>
        Text.Replace("{amount}", measure.Amount.ToString()).Replace("{goal}", measure.Goal.ToString());
}
