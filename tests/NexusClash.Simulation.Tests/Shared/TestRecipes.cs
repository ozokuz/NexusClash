using System.Linq;
using System.Numerics;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Goods;
using NexusClash.Simulation.Matches;
using NexusClash.Simulation.Orders;

namespace NexusClash.Simulation.Tests.Shared;

/// <summary>The test Faction with a Works, a factory that knows three recipes, simpler than those of any shipped building.</summary>
internal static class TestRecipes
{
    public static readonly DefinitionId Works = new("test_works");

    /// <summary>The Works' first recipe: 2 Ore → 1 Metal in 4 s.</summary>
    public static readonly DefinitionId Plain = new("test_plain");

    /// <summary>1 Wood and 1 Ore → 3 Metal in 6 s, with 2 Crystal as a by-product.</summary>
    public static readonly DefinitionId Rich = new("test_rich");

    /// <summary>1 Wood → 1 Metal in 4 s, on a Crystal Deposit only.</summary>
    public static readonly DefinitionId OnCrystal = new("test_on_crystal");

    public static readonly Vector3 WorksSpot = new(5f, 0f, 5f);

    /// <summary>How long a switch takes in the test definitions' Match mode.</summary>
    public static readonly int SwitchTicks = Ticks(TestMatches.ShortCombat.RecipeSwitchSeconds);

    public static int Ticks(float seconds) => (int)System.MathF.Round(seconds * TickRate.TicksPerSecond);

    public static MatchDefinitions Definitions()
    {
        MatchDefinitions from = TestMatches.Definitions();
        FactoryRecipeRecord plain = new()
        {
            Id = Plain,
            Factory = Works,
            Inputs = ShippedGoods.Of(ore: 2),
            Outputs = ShippedGoods.Of(metal: 1),
            CycleSeconds = 4f,
        };
        return from.With(
            buildings: [.. from.Buildings, from.GetBuilding(TestMatches.MetalFactory) with { Id = Works, SightRange = 8f }],
            recipes:
            [
                .. from.Recipes,
                plain,
                plain with
                {
                    Id = Rich, Inputs = ShippedGoods.Of(wood: 1, ore: 1), CycleSeconds = 6f,
                    Outputs = [new GoodAmount(ShippedGoods.Metal, 3), new GoodAmount(ShippedGoods.Crystal, 2)],
                },
                plain with { Id = OnCrystal, Inputs = ShippedGoods.Of(wood: 1), OnDeposit = ShippedGoods.Crystal },
            ],
            factions: [.. from.Factions.Select(faction => faction with { Buildings = [.. faction.Buildings, Works] })]);
    }

    /// <summary>A match on flat ground where Cyan has a finished Works and <paramref name="goods"/>.</summary>
    public static Match OnFlatGround(GoodAmounts goods, out EntityId works, bool fogOfWar = false)
    {
        Match match = TestMatches.OnFlatGround(fogOfWar: fogOfWar, definitions: Definitions());
        TestMatches.SetGoods(match, SideId.Cyan, goods);
        works = match.AddBuilding(SideId.Cyan, Works, WorksSpot);
        return match;
    }

    /// <summary>Orders <paramref name="factory"/>'s owner's switch to <paramref name="recipe"/> and runs the tick it applies in.</summary>
    public static OrderOutcome Switch(Match match, EntityId factory, DefinitionId recipe)
    {
        SideId side = match.GetBuilding(factory).Side;
        return TestMatches.Order(match, side, MatchOrder.SwitchRecipe(side, factory, recipe));
    }
}
