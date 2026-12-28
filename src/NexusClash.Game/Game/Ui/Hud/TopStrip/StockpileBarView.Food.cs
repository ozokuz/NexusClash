using Godot;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Matches;
using NexusClash.Simulation.Views;
using NexusClash.Ui.Kit;

namespace NexusClash.Ui.Hud.TopStrip;

/// <summary>For how long the Side's food lasts, on the Stockpile bar; nothing for a Side whose people don't eat.</summary>
public sealed partial class StockpileBarView
{
    [Export] private PanelContainer _foodEntry = null!;
    [Export] private Label _food = null!;

    /// <summary>"14 min", "50 s", "none"; empty for a Side whose people don't eat.</summary>
    public string FoodText => _foodEntry.Visible ? _food.Text : string.Empty;

    private FoodState? Food => _side != null && _match != null && GodotObject.IsInstanceValid(_match) ? _match.LastView?.SideOf(_side.Side)?.Food : null;

    private PeopleRecord? People => _match?.Definitions?.ModeOrDefault(_match.Config.Mode).People;

    private void RefreshFood()
    {
        FoodState? food = Food;
        UiKit.SetActive(_foodEntry, food != null);
        if (food is not FoodState state)
        {
            return;
        }

        string variation = (state.Meals == 0 ? UiTextStyle.SmallBoldBad : state.Seconds < People?.LowFoodSeconds ? UiTextStyle.StockpileAmountAmber : UiTextStyle.StockpileAmount).Variation;
        if (_food.ThemeTypeVariation != variation)
        {
            _food.ThemeTypeVariation = variation;
        }

        UiKit.SetSteadyText(_food, state.Meals == 0 ? "none" : state.Eaters == 0 ? $"{state.Meals}" : state.Seconds >= 60 ? $"{state.Seconds / 60} min" : $"{state.Seconds} s", "00 min");
    }

    private TooltipContent FoodTooltip()
    {
        if (Food is not FoodState food || People is not PeopleRecord rules)
        {
            return new TooltipContent();
        }

        string hungry = food.Hungry == 0 ? string.Empty : food.Hungry == 1 ? "1 is hungry and works slower. " : $"{food.Hungry} are hungry and work slower. ";
        return new TooltipContent
        {
            Title = "Food",
            Body = $"{food.Meals} {(food.Meals == 1 ? "meal" : "meals")} for {food.Eaters} people, who each eat one every {rules.MealSeconds / 60f:0.#} min. {hungry}"
                + "They eat at the HQ, at Depots and at Granaries: food elsewhere has to be hauled there first. Whoever works a long shift eats double.",
            Warning = food.Meals == 0 ? "No food: people work slower and no new ones come. Nobody dies of it." : null!,
        };
    }
}
