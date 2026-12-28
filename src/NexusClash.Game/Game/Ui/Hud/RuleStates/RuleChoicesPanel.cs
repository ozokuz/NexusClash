using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using NexusClash.Factions.Rules;
using NexusClash.Simulation;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Views;
using NexusClash.Ui.Kit;

namespace NexusClash.Ui.Hud.RuleStates;

/// <summary>What the player may choose for a Rule state that asks for it, such as the Oaths on offer. It is authored in rule_choices.tscn and opens beside the panel of the Rule states.</summary>
public sealed partial class RuleChoicesPanel : Node
{
    [Export] private UiPanel _panel = null!;
    [Export] private Label _title = null!;
    [Export] private Container _list = null!;
    [Export] private PackedScene _choiceScene = null!;

    private readonly List<RuleChoiceButton> _choices = [];

    public UiPanel Panel => _panel;

    /// <summary>The choices on offer; empty while it is closed.</summary>
    public IReadOnlyList<RuleChoiceButton> Choices => _panel.Visible ? _choices : [];

    /// <summary>Raised when the player clicks a choice.</summary>
    public event Action<DefinitionId>? Chosen;

    public void Close() => UiKit.SetActive(_panel, false);

    /// <summary>Opens it with the choices of <paramref name="state"/>.</summary>
    public void Show(RuleStateView state, RuleDefinition? rule)
    {
        UiKit.SetText(_title, rule?.StatusOf(state.Status)?.ChoicePrompt);
        if (!_choices.Select(choice => choice.Choice).SequenceEqual(state.Choices))
        {
            MakeChoices(state, rule);
        }

        UiKit.SetActive(_panel, true);
    }

    private void MakeChoices(RuleStateView state, RuleDefinition? rule)
    {
        foreach (RuleChoiceButton old in _choices)
        {
            _list.RemoveChild(old.Button);
            old.Button.QueueFree();
        }

        _choices.Clear();
        foreach (DefinitionId choice in state.Choices)
        {
            UiButton button = _choiceScene.Instantiate<UiButton>();
            _list.AddChild(button);
            RuleChoiceButton view = button.GetNode<RuleChoiceButton>("%RuleChoiceLogic");
            view.ShowChoice(choice, rule?.SubjectOf(choice));
            button.Pressed += () => Chosen?.Invoke(choice);
            _choices.Add(view);
        }
    }
}
