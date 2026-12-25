using Godot;

namespace NexusClash.Factions.Rules;

/// <summary>One thing a rule's state can be about or a Side can choose, with its name, text and icon.</summary>
[GlobalClass]
public partial class RuleSubjectDefinition : Resource
{
    [Export] public string Id { get; set; } = string.Empty;
    [Export] public string DisplayName { get; set; } = string.Empty;

    /// <summary>What it is and does; a rule with numbers fills them in (<see cref="Describe"/>).</summary>
    [Export(PropertyHint.MultilineText)] public string Description { get; set; } = string.Empty;
    [Export] public Texture2D? Icon { get; set; }

    /// <summary>The <see cref="Description"/> with its numbers.</summary>
    public virtual string Describe() => Description;
}
