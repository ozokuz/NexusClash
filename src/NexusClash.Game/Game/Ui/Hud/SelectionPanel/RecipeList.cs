using System.Collections.Generic;
using System.Linq;
using Godot;
using NexusClash.App;
using NexusClash.Data;
using NexusClash.Match;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Goods;
using NexusClash.Simulation.Orders;
using NexusClash.Simulation.Views;
using NexusClash.Systems.Lan;
using NexusClash.Systems.Orders;
using NexusClash.Ui.Kit;

namespace NexusClash.Ui.Hud.SelectionPanel;

/// <summary>
/// The Info card's recipes of one of the player's own factories that knows several, authored in recipe_list.tscn:
/// a <see cref="RecipeCard"/> for each. Picking one orders the factory to switch to it.
/// </summary>
public sealed partial class RecipeList : VBoxContainer
{
    [Export] private PackedScene _cardScene = null!;

    private readonly List<RecipeCard> _cards = [];
    private ValueList<FactoryRecipeRecord> _recipes = [];
    private BuildingView? _building;
    private MatchController? _match;

    public bool IsShown => Visible;
    public IReadOnlyList<RecipeCard> Cards => Visible ? _cards : [];

    /// <summary>Shows the cards when <paramref name="building"/> knows several recipes and the player <paramref name="controls"/> it, or else hides them.</summary>
    public void Refresh(BuildingView building, MatchController? match, bool controls, GoodAmounts? available, MatchGoods goods)
    {
        if (!controls || match?.Definitions?.RecipesOf(building.Definition) is not { Count: > 1 } recipes)
        {
            Clear();
            return;
        }

        _building = building;
        _match = match;
        if (!recipes.SequenceEqual(_recipes))
        {
            _recipes = recipes;
            MakeCards();
        }

        DefinitionId? active = building.Detail?.AutomaticFactory?.Recipe;
        int times = building.Bigger is { IsClosed: false } ? match.Definitions.ModeOrDefault(match.Config.Mode).Economy?.Bigger?.Times ?? 1 : 1;
        for (int i = 0; i < _cards.Count; i++)
        {
            bool isActive = recipes[i].Id == active;
            _cards[i].Show(recipes[i].Times(times), isActive, isActive ? building.Switching?.SecondsLeft : null, available, goods);
        }

        UiKit.SetActive(this, true);
    }

    /// <summary>Hides the cards and forgets the building.</summary>
    public void Clear()
    {
        _building = null;
        _match = null;
        UiKit.SetActive(this, false);
    }

    private void MakeCards()
    {
        foreach (RecipeCard old in _cards)
        {
            RemoveChild(old);
            old.QueueFree();
        }

        _cards.Clear();
        foreach (FactoryRecipeRecord recipe in _recipes)
        {
            RecipeCard card = _cardScene.Instantiate<RecipeCard>();
            card.Name = $"Recipe_{recipe.Id}";
            AddChild(card);
            card.Picked += OnPicked;
            _cards.Add(card);
        }
    }

    private void OnPicked(DefinitionId recipe)
    {
        if (_building is not BuildingView building || _match is not MatchController match
            || building.Detail?.AutomaticFactory?.Recipe == recipe
            || LanSession.From(this) is { IsLanMatch: true, IsGameplayReady: false })
        {
            return;
        }

        NexusClashAudio.PlayCue(this, AudioCue.UiClick);
        match.Submit(
            MatchOrder.SwitchRecipe(building.Side, building.Id, recipe),
            outcome => match.ReportRefusal(OrderRejectionText.Format(outcome)));
    }
}
