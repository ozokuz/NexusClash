using System.Collections.Generic;
using System.Linq;
using Godot;
using NexusClash.Data;
using NexusClash.Match;
using NexusClash.Simulation.Buildings;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Economy;
using NexusClash.Simulation.Goods;
using NexusClash.Simulation.Orders;
using NexusClash.Simulation.Views;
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
        if (!controls || match?.Definitions?.RecipesOf(building.Definition) is not { Count: > 1 } known)
        {
            Clear();
            return;
        }

        MatchModeRecord mode = match.Definitions.ModeOrDefault(match.Config.Mode);
        ValueList<FactoryRecipeRecord> recipes = match.LastView is MatchView view ? [.. known.Select(recipe => ShockSources.InShock(view, match.Definitions, mode, building.Id, SideCards.RecipeFor(view, mode, building.Side, match.Definitions.AsUpgraded(recipe, building.WorkingUpgrade, mode, match.MasterTimesAt(building)))))] : known;
        _building = building;
        _match = match;
        if (!recipes.SequenceEqual(_recipes))
        {
            _recipes = recipes;
            MakeCards();
        }

        DefinitionId? active = building.Detail?.AutomaticFactory?.Recipe;
        for (int i = 0; i < _cards.Count; i++)
        {
            bool isActive = recipes[i].Id == active;
            _cards[i].Show(recipes[i], isActive, isActive ? building.Switching?.SecondsLeft : null, available, goods, match.LockTextOf(building.Side, recipes[i].Id, place: building.Position));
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
        if (_building is not BuildingView building || building.Detail?.AutomaticFactory?.Recipe == recipe)
        {
            return;
        }

        HudOrders.Give(this, _match, MatchOrder.SwitchRecipe(building.Side, building.Id, recipe));
    }
}
