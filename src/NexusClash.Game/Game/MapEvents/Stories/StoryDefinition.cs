using Godot;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Events;

namespace NexusClash.MapEvents.Stories;

/// <summary>Editor-authored chain of Map events. <see cref="StoryRules"/> has the rules in full.</summary>
public abstract partial class StoryDefinition : Resource
{
    /// <summary>The story's stable id in lowercase snake_case.</summary>
    [Export] public string Id { get; set; } = string.Empty;
    [Export] public string DisplayName { get; set; } = string.Empty;

    /// <summary>The event it begins with.</summary>
    [Export] public MapEventDefinition? First { get; set; }

    /// <summary>How many other events come between two steps, at least.</summary>
    [Export] public int LeastBetween { get; set; } = 2;

    /// <summary>The same at most.</summary>
    [Export] public int MostBetween { get; set; } = 3;

    public abstract StoryRules ToRecord();

    /// <summary>What <paramref name="note"/> says in one sentence.</summary>
    public abstract string TextOf(StoryNote note);

    /// <summary>What there is to see of it now, for whoever has it; empty for nothing to tell.</summary>
    public virtual string StateText(NexusClash.Simulation.Views.StoryView story) => string.Empty;

    private protected static DefinitionId IdOf(MapEventDefinition? step) => new(step?.Id ?? string.Empty);
}
