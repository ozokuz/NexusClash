using System.Linq;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Goods;
using NexusClash.Simulation.Matches;
using NexusClash.Simulation.Orders;
using NexusClash.Simulation.Tests.Shared;
using NexusClash.Simulation.Views;
using static NexusClash.Simulation.Tests.Shared.TestRecipes;

namespace NexusClash.Simulation.Tests.Production;

/// <summary>A factory with a field (<see cref="FieldRecord"/>): three harvests tire it, and 6 s of rest bring it back.</summary>
public sealed class FieldTests
{
    [Fact]
    public void AFieldGivesHalfAfterItsHarvestsUntilItHasRestedInFull()
    {
        Match match = NewMatch(out EntityId farm);
        RunHarvests(match, 3);
        Assert.Equal(12, Metal(match));
        Assert.True(IsTired(match, farm));

        RunHarvests(match, 2);
        Assert.Equal(16, Metal(match));

        // Half a rest isn't enough, though it had its effect.
        Rest(match, farm, 3f);
        Assert.True(IsTired(match, farm));
        Assert.InRange(TirednessOf(match, farm), 0.45f, 0.55f);
        Rest(match, farm, 3.2f);
        Assert.False(IsTired(match, farm));

        RunHarvests(match, 1);
        Assert.Equal(20, Metal(match));
    }

    [Fact]
    public void AFieldThatRestsBetweenHarvestsNeverTires()
    {
        Match match = NewMatch(out EntityId farm);
        for (int i = 0; i < 5; i++)
        {
            RunHarvests(match, 1);
            Rest(match, farm, 2.1f);
        }

        Assert.False(IsTired(match, farm));
        Assert.Equal(20, Metal(match));
    }

    /// <summary>A match where Cyan's Works gives 4 Metal for 2 Ore every 4 s, from a field.</summary>
    private static Match NewMatch(out EntityId farm)
    {
        MatchDefinitions from = TestRecipes.Definitions();
        MatchDefinitions definitions = from.With(
            buildings: [.. from.Buildings.Select(building => building.Id == Works
                ? building with { Field = new FieldRecord { CyclesUntilTired = 3, RestSeconds = 6f, TiredOutput = 0.5f } }
                : building)],
            recipes: [.. from.Recipes.Select(recipe => recipe.Id == Plain ? recipe with { Outputs = [new GoodAmount(ShippedGoods.Metal, 4)] } : recipe)]);
        Match match = TestMatches.OnFlatGround(definitions: definitions);
        TestMatches.SetGoods(match, SideId.Cyan, ShippedGoods.Of(ore: 100));
        farm = match.AddBuilding(SideId.Cyan, Works, WorksSpot);
        return match;
    }

    private static void RunHarvests(Match match, int harvests)
    {
        int before = Metal(match);
        int seen = 0;
        while (seen < harvests)
        {
            TestMatches.RunTicks(match, 1);
            int now = Metal(match);
            seen += now > before ? 1 : 0;
            before = now;
        }
    }

    /// <summary>Pauses <paramref name="farm"/> for <paramref name="seconds"/>.</summary>
    private static void Rest(Match match, EntityId farm, float seconds)
    {
        TestOrders.OnBuilding(match, MatchOrderKind.PauseAutomaticFactory, farm, 1);
        TestMatches.RunTicks(match, Ticks(seconds));
        TestOrders.OnBuilding(match, MatchOrderKind.PauseAutomaticFactory, farm, 0);
    }

    private static int Metal(Match match) => TestMatches.GoodsOf(match, SideId.Cyan)[ShippedGoods.Metal];

    private static bool IsTired(Match match, EntityId farm) => match.GetBuilding(farm).AutomaticFactory!.IsTired;

    private static float TirednessOf(Match match, EntityId farm) =>
        Observer.Observe(match, Viewer.Of(SideId.Cyan)).Buildings.Single(building => building.Id == farm).Detail!.AutomaticFactory!.Tiredness!.Value;
}
