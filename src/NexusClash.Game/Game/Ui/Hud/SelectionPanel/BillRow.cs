using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using NexusClash.Data;
using NexusClash.Simulation.Definitions;
using NexusClash.Ui.Kit;

namespace NexusClash.Ui.Hud.SelectionPanel;

/// <summary>
/// One line of the Bill on an HQ, authored in bill_row.tscn: the Good that pays it with how much was brought and is asked for, and a button
/// (bill_choice.tscn) for each Good that would pay it instead.
/// </summary>
public sealed partial class BillRow : HBoxContainer
{
    private const int FontSize = 12;
    private const float IconSize = 16f;

    [Export] private UiCostEntry _entry = null!;
    [Export] private Container _others = null!;
    [Export] private PackedScene _choiceScene = null!;

    private readonly List<UiButton> _buttons = [];
    private DefinitionId[] _offered = [];

    /// <summary>Raised with the Good the player wants to pay with instead.</summary>
    public event Action<DefinitionId>? Chosen;

    /// <summary>The Good that pays the line now.</summary>
    public DefinitionId Good => _entry.Good;

    /// <summary>"12/60 Bricks" once the Bill is on the HQ, "60 Bricks" before.</summary>
    public string AmountText => _entry.Amount.Text;

    /// <summary>The buttons for the other Goods, in the order of the Bill.</summary>
    public IReadOnlyList<UiButton> Others => [.. _buttons.Where(button => button.Visible)];

    /// <param name="line">The line of the Bill.</param>
    /// <param name="choice">Which of its choices pays it.</param>
    /// <param name="brought">How much of that was brought; null while there is no Bill on the HQ.</param>
    /// <param name="stored">How much of that the Side has, to tell what it lacks; null when unknown.</param>
    /// <param name="canChoose">True when the player may choose another.</param>
    /// <param name="goods">The match's Goods.</param>
    public void Show(BillLineRecord line, int choice, int? brought, int? stored, bool canChoose, MatchGoods goods)
    {
        GoodAmount paid = line.Choices[choice];
        string name = goods.GetDisplayName(paid.Good);
        _entry.ShowGood(paid.Good, goods.GetIcon(paid.Good));
        _entry.SetIconSize(IconSize);
        UiKit.SetText(_entry.Amount, brought is int here ? $"{here}/{paid.Amount} {name}" : $"{paid.Amount} {name}");
        bool isShort = brought == null && stored < paid.Amount;
        _entry.SetAmountVariation(UiStyles.CostAmount(FontSize, isShort ? UiCostAmountState.Short : brought >= paid.Amount ? UiCostAmountState.Muted : UiCostAmountState.Normal));

        GoodAmount[] others = canChoose ? [.. line.Choices.Where(other => other.Good != paid.Good)] : [];
        _offered = [.. others.Select(other => other.Good)];
        while (_buttons.Count < others.Length)
        {
            int index = _buttons.Count;
            UiButton added = _choiceScene.Instantiate<UiButton>();
            added.Name = $"Choice{index}";
            _others.AddChild(added);
            added.Pressed += () => Chosen?.Invoke(_offered[index]);
            UiKit.AddTooltip(added, () => new TooltipContent
            {
                Title = $"Pay with {goods.GetDisplayName(_offered[index])}",
                Body = "What was brought for this line already goes back into the HQ.",
            });
            _buttons.Add(added);
        }

        for (int i = 0; i < _buttons.Count; i++)
        {
            UiKit.SetActive(_buttons[i], i < others.Length);
            if (i < others.Length)
            {
                _buttons[i].Text = $"or {others[i].Amount} {goods.GetDisplayName(others[i].Good)}";
            }
        }
    }
}
