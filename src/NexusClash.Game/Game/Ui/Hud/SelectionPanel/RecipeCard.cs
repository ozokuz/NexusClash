using System;
using Godot;
using NexusClash.Data;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Goods;
using NexusClash.Ui.Kit;

namespace NexusClash.Ui.Hud.SelectionPanel;

/// <summary>
/// One recipe of a factory that knows several, authored in recipe_card.tscn: what a cycle takes and makes,
/// how long it lasts, and below that whether it is the active one or needs a Deposit. Clicking it switches to it.
/// </summary>
public sealed partial class RecipeCard : MarginContainer
{
    [Export] private UiButton _button = null!;
    [Export] private UiCostRow _amounts = null!;
    [Export] private Label _time = null!;
    [Export] private Label _note = null!;

    public event Action<DefinitionId>? Picked;

    public DefinitionId Recipe { get; private set; }
    public UiButton Button => _button;
    public UiCostRow Amounts => _amounts;

    /// <summary>"Active", "Ready in 12s", "Only on a Crystal Deposit"; empty when there is nothing to say.</summary>
    public string NoteText => _note.Visible ? _note.Text : string.Empty;

    public bool IsActive { get; private set; }

    /// <param name="recipe">The recipe to show.</param>
    /// <param name="isActive">True when the factory runs it, or is getting ready for it.</param>
    /// <param name="switchSecondsLeft">How long the factory still gets ready for it; null when it doesn't.</param>
    /// <param name="available">The Goods there are to pay a cycle with; null when unknown.</param>
    /// <param name="goods">The match's Goods.</param>
    /// <param name="lockedBecause">What the Side lacks to run it; null when it may.</param>
    public void Show(FactoryRecipeRecord recipe, bool isActive, float? switchSecondsLeft, GoodAmounts? available, MatchGoods goods, string? lockedBecause = null)
    {
        Recipe = recipe.Id;
        IsActive = isActive;
        _amounts.SetRecipe(recipe.Inputs, recipe.Outputs, available, goods);
        UiKit.SetText(_time, StatusText.CycleTime(recipe.CycleSeconds));
        string note = switchSecondsLeft is float left ? $"Ready in {Mathf.CeilToInt(left)}s"
            : isActive ? "Active"
            : lockedBecause != null ? lockedBecause
            : recipe.OnDeposit is DefinitionId deposit ? $"Only on a {goods.GetDisplayName(deposit)} Deposit"
            : string.Empty;
        UiKit.SetText(_note, note);
        UiKit.SetActive(_note, note.Length > 0);
        _button.Interactable = isActive || lockedBecause == null;
        _button.ThemeTypeVariation = isActive ? UiStyles.BuildCardActiveButton : UiStyles.HudSmallButton;
    }

    /// <summary>Connected to the button in recipe_card.tscn.</summary>
    public void OnPressed() => Picked?.Invoke(Recipe);
}
