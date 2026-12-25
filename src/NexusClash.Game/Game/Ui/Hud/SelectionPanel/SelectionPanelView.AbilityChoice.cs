using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using NexusClash.App;
using NexusClash.Heroes;
using NexusClash.Player;
using NexusClash.Simulation.Goods;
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
        if (!isOffered)
        {
            return;
        }

        // What a share of the Stockpile comes to changes with it.
        UiKit.SetText(_choicePrompt, string.Join('\n', (string[])[$"{OfferedChoice!.DisplayName}: choose", .. OfferedChoiceNames.Select(DescribeChoice).OfType<string>()]));
        if (OfferedChoice == _shownChoice && OfferedChoiceNames.SequenceEqual(_shownChoiceNames))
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
        for (int number = 1; number <= OfferedChoiceNames.Count; number++)
        {
            MakeChoiceButton(OfferedChoiceNames[number - 1], number);
        }
    }

    /// <summary>"Half: Hoard drops from level 4 to 2"; null for a choice that spends nothing now, or when no rule of the Faction cares.</summary>
    private string? DescribeChoice(string name, int index) =>
        _match?.DescribePurchase(CostOfChoice(index + 1)) is { Length: > 0 } effect ? $"{name}: {effect}" : null;

    /// <summary>What choice <paramref name="number"/> of the offered ability would spend now; nothing for most abilities.</summary>
    private GoodAmounts CostOfChoice(int number) => OfferedChoice is { Effect: { } effect } ability && number <= ability.Choices.Length && StockpileAmounts() is GoodAmounts stockpile
        ? effect.CostOf(stockpile, ability.Choices[number - 1])
        : default;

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

        if (!CostOfChoice(number).IsEmpty)
        {
            UiKit.AddTooltip(button, () => ChoiceTooltip(text, number));
        }

        button.Pressed += () => OnChoiceMade(number);
        _choiceButtons.Add(button);
    }

    private TooltipContent ChoiceTooltip(string name, int number)
    {
        GoodAmounts cost = CostOfChoice(number);
        return new TooltipContent
        {
            Title = $"{OfferedChoice?.DisplayName}: {name}",
            Cost = cost,
            Goods = _match?.Config?.Goods,
            Available = StockpileAmounts(),
            CostEffect = _match?.DescribePurchase(cost),
        };
    }

    private void OnChoiceMade(int number)
    {
        NexusClashAudio.PlayCue(this, AudioCue.UiClick);
        ChoiceMade?.Invoke(number);
        RefreshNow();
    }
}
