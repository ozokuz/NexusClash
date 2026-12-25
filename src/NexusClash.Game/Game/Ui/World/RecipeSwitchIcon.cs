using Godot;
using NexusClash.Data;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Views;

namespace NexusClash.Ui.World;

/// <summary>
/// The icons above a factory that switches recipes, authored in recipe_switch_icon.tscn: turning arrows and the Good it will
/// make. Everyone who sees the building sees them, as they can't select an enemy's.
/// </summary>
public sealed partial class RecipeSwitchIcon : Node3D
{
    [Export] private Sprite3D _good = null!;

    /// <summary>The icon of the Good it will make; null when the match has no such recipe.</summary>
    public Texture2D? Good => _good.Texture;

    /// <summary>Shows the icons while <paramref name="view"/> switches, with the main Good of the recipe it switches to in <paramref name="definitions"/>.</summary>
    public void ShowFor(BuildingView view, MatchDefinitions? definitions)
    {
        RecipeSwitchView? switching = view.IsRemembered ? null : view.Switching;
        Visible = switching != null;
        if (switching != null)
        {
            _good.Texture = definitions != null && definitions.TryGetRecipe(switching.Recipe, out FactoryRecipeRecord? recipe)
                ? GoodCatalog.GetIcon(recipe.MainGood)
                : null;
        }
    }
}
