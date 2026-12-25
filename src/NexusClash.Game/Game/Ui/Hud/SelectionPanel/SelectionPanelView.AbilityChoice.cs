using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using NexusClash.App;
using NexusClash.Heroes;
using NexusClash.Player;
using NexusClash.Ui.Kit;

namespace NexusClash.Ui.Hud.SelectionPanel;

/// <summary>The choice an ability asks for before it is cast, under the abilities in the selection panel: a button for each, with the digit that makes it.</summary>
public sealed partial class SelectionPanelView
{
    [Export] private Container _choiceRoot = null!;
    [Export] private Label _choicePrompt = null!;
    [Export] private Container _choiceRow = null!;
    [Export] private PackedScene _choiceButtonScene = null!;

    private readonly List<UiButton> _choiceButtons = [];
    private AbilityDefinition? _shownChoice;
    private IReadOnlyList<string> _shownChoiceNames = [];

    /// <summary>Raised when the player clicks a choice, with its number from 1.</summary>
    public event Action<int>? ChoiceMade;

    /// <summary>The ability whose choices are on offer; null for none.</summary>
    public AbilityDefinition? OfferedChoice { get; set; }

    /// <summary>What each of its choices is called, in order.</summary>
    public IReadOnlyList<string> OfferedChoiceNames { get; set; } = [];

    /// <summary>The choices shown now, in order.</summary>
    public IReadOnlyList<UiButton> ChoiceButtons => _choiceRoot.Visible ? _choiceButtons : [];

    private void RefreshChoice()
    {
        bool isOffered = OfferedChoice != null && _abilityRow.Visible;
        UiKit.SetActive(_choiceRoot, isOffered);
        if (!isOffered || (OfferedChoice == _shownChoice && OfferedChoiceNames.SequenceEqual(_shownChoiceNames)))
        {
            return;
        }

        _shownChoice = OfferedChoice;
        _shownChoiceNames = OfferedChoiceNames;
        foreach (UiButton old in _choiceButtons)
        {
            _choiceRow.RemoveChild(old);
            old.QueueFree();
        }

        _choiceButtons.Clear();
        UiKit.SetText(_choicePrompt, $"{OfferedChoice!.DisplayName}: choose");
        for (int number = 1; number <= OfferedChoiceNames.Count; number++)
        {
            MakeChoiceButton(OfferedChoiceNames[number - 1], number);
        }
    }

    private void MakeChoiceButton(string text, int number)
    {
        UiButton button = _choiceButtonScene.Instantiate<UiButton>();
        button.Name = $"Choice_{number}";
        _choiceRow.AddChild(button);
        button.Text = text;
        Key key = ControlBindings.ChoiceKey(number);
        if (button.Badge is UiHotkeyBadge badge)
        {
            badge.Visible = key != Key.None;
            badge.Key = key != Key.None ? ControlBindings.KeyLabel(key) : string.Empty;
        }

        button.Pressed += () => OnChoiceMade(number);
        _choiceButtons.Add(button);
    }

    private void OnChoiceMade(int number)
    {
        NexusClashAudio.PlayCue(this, AudioCue.UiClick);
        ChoiceMade?.Invoke(number);
        RefreshNow();
    }
}
