using Godot;
using NexusClash.Factions.Rules;
using NexusClash.Simulation.Definitions;
using NexusClash.Ui.Kit;

namespace NexusClash.Ui.Hud.RuleStates;

/// <summary>One thing a Side can choose, authored in rule_choice_button.tscn: its icon, name and what it does.</summary>
public sealed partial class RuleChoiceButton : Node
{
    [Export] private UiButton _button = null!;
    [Export] private TextureRect _icon = null!;
    [Export] private Label _name = null!;
    [Export] private Label _description = null!;

    public UiButton Button => _button;
    public DefinitionId Choice { get; private set; }
    public string NameText => _name.Text;
    public string DescriptionText => _description.Text;

    public void ShowChoice(DefinitionId choice, RuleSubjectDefinition? subject)
    {
        Choice = choice;
        UiKit.SetText(_name, subject?.DisplayName ?? choice.Value);
        UiKit.SetText(_description, subject?.Describe());
        _icon.Texture = subject?.Icon;
        UiKit.SetActive(_icon, subject?.Icon != null);
        UiKit.AddTooltip(_button, new TooltipContent { Title = _name.Text, Body = _description.Text });
    }
}
