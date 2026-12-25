using System;
using System.Collections.Generic;
using Godot;
using NexusClash.Data;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Goods;

namespace NexusClash.Factions.Rules;

/// <summary>
/// Base of a Faction's rule that has something to show for the whole Side: the words and icons for its Rule
/// state (<see cref="NexusClash.Simulation.Views.RuleStateView"/>), which the HUD draws the same way for every rule.
/// Each kind of rule adds its own numbers.
/// </summary>
public abstract partial class RuleDefinition : Resource
{
    /// <summary>The words for each state the rule can be in.</summary>
    [Export] public RuleStatusDefinition[] Statuses { get; set; } = [];

    /// <summary>The words for each number it counts.</summary>
    [Export] public RuleMeasureDefinition[] Measures { get; set; } = [];

    /// <summary>The id the simulation gives this rule's states.</summary>
    public abstract DefinitionId Rule { get; }

    /// <summary>What its states can be about and what a Side can choose.</summary>
    public virtual IReadOnlyList<RuleSubjectDefinition> Subjects => [];

    /// <summary>What paying <paramref name="cost"/> out of <paramref name="available"/>, which covers it, would do by this rule; null when nothing.</summary>
    /// <param name="goods">The Goods of the match.</param>
    public virtual string? DescribePurchase(GoodAmounts available, GoodAmounts cost, ValueList<GoodRecord> goods) => null;

    public RuleStatusDefinition? StatusOf(DefinitionId id) => Array.Find(Statuses, status => status.Id == id.Value);

    /// <summary>What <paramref name="status"/> means, with this rule's numbers.</summary>
    public string Describe(RuleStatusDefinition status) => DataText.Fill(status.Description, this);

    public RuleMeasureDefinition? MeasureOf(DefinitionId id) => Array.Find(Measures, measure => measure.Id == id.Value);

    public RuleSubjectDefinition? SubjectOf(DefinitionId? id)
    {
        foreach (RuleSubjectDefinition subject in Subjects)
        {
            if (subject.Id == id?.Value)
            {
                return subject;
            }
        }

        return null;
    }
}
