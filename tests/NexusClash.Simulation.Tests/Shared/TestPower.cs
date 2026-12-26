using System.Linq;
using System.Numerics;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Goods;
using NexusClash.Simulation.Matches;
using NexusClash.Simulation.Orders;
using NexusClash.Simulation.Power;
using Xunit;

namespace NexusClash.Simulation.Tests.Shared;

/// <summary>
/// Power networks in a colony of the Clankers, whose factories need them. The HQ, which makes some power, stands in the west; what is put east
/// of the middle is out of its reach.
/// </summary>
internal static class TestPower
{
    public static readonly DefinitionId Generator = new("generator");
    public static readonly DefinitionId Pylon = new("pylon");
    public static readonly DefinitionId Accumulator = new("clanker_accumulator");
    public static readonly DefinitionId Coal = new("coal");

    public static Match Begin(params string[] changes) => TestColonies.Begin(TestFactions.Clankers, changes: changes);

    public static EntityId Add(Match match, DefinitionId building, float x, float z) => match.AddBuilding(SideId.Cyan, building, new Vector3(x, 0f, z));

    /// <summary>A Metal Factory with Goods for a long time.</summary>
    public static EntityId AddFactory(Match match, float x, float z)
    {
        EntityId factory = Add(match, TestMatches.MetalFactory, x, z);
        match.StageGoods(factory, StoreRole.InTray, [new GoodAmount(ShippedGoods.Wood, 300), new GoodAmount(ShippedGoods.Ore, 300)]);
        return factory;
    }

    /// <summary>A small Generator that burns Coal, of which it has enough for <paramref name="fires"/>.</summary>
    public static EntityId AddGenerator(Match match, float x, float z, int fires = 20)
    {
        EntityId generator = Add(match, Generator, x, z);
        BurnCoal(match, generator, fires);
        return generator;
    }

    public static void BurnCoal(Match match, EntityId generator, int fires)
    {
        FactoryRecipeRecord recipe = match.Definitions.RecipesOf(match.GetBuilding(generator).Definition).First(recipe => recipe.MainGood == Coal);
        TestMatches.Order(match, SideId.Cyan, MatchOrder.SwitchRecipe(SideId.Cyan, generator, recipe.Id));
        if (fires > 0)
        {
            match.StageGoods(generator, StoreRole.InTray, recipe.Inputs.Times(fires));
        }
    }

    public static void Destroy(Match match, EntityId building)
    {
        Assert.True(TestOrders.OnBuilding(match, MatchOrderKind.DebugDestroy, building).Succeeded);
        TestMatches.RunTicks(match, 2);
    }

    /// <summary>What <paramref name="building"/> gets of the power it wants, in thousandths.</summary>
    public static int ShareOf(Match match, EntityId building) => match.GetBuilding(building).Power.Share;

    public static void SetCircuit(Match match, EntityId building, PowerCircuit circuit) =>
        Assert.True(TestMatches.Order(match, SideId.Cyan, MatchOrder.SetCircuit(SideId.Cyan, building, circuit)).Succeeded);
}
