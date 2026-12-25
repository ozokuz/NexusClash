using Godot;

namespace NexusClash.Factions.Rules;

/// <summary>Whether a Rule state is good or bad news for the Side that has it.</summary>
public enum RuleTone
{
    Plain = 0,
    Good = 1,
    Bad = 2,
}

/// <summary>The words and icon for one state a rule can be in.</summary>
[GlobalClass]
public sealed partial class RuleStatusDefinition : Resource
{
    /// <summary>What stands in <see cref="Title"/> for the name of what the state is about.</summary>
    public const string SubjectPlaceholder = "{subject}";

    [Export] public string Id { get; set; } = string.Empty;

    /// <summary>The state in a few words, such as "Sworn: {subject}".</summary>
    [Export] public string Title { get; set; } = string.Empty;

    /// <summary>What it means, for the tooltip, with the numbers of its <see cref="RuleDefinition"/> (<see cref="RuleDefinition.Describe"/>).</summary>
    [Export(PropertyHint.MultilineText)] public string Description { get; set; } = string.Empty;

    [Export] public RuleTone Tone { get; set; }

    /// <summary>Its icon; null to show the icon of what it is about.</summary>
    [Export] public Texture2D? Icon { get; set; }

    /// <summary>For a state that offers a choice: the text of the button that opens it, and the heading over the choices.</summary>
    [Export] public string ChoicePrompt { get; set; } = string.Empty;

    /// <summary>For a state that offers a choice: why the Side can't choose now.</summary>
    [Export] public string ChoiceBlocked { get; set; } = string.Empty;
}
