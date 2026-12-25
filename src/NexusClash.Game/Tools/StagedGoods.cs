using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Goods;

namespace NexusClash.Tools;

/// <summary>The shipped Raw resources and amounts of the shipped Goods for staged screenshots.</summary>
internal static class StagedGoods
{
    public static readonly DefinitionId Wood = new("wood");
    public static readonly DefinitionId Ore = new("ore");
    public static readonly DefinitionId Crystal = new("crystal");

    public static GoodAmounts Of(int wood, int ore, int crystal, int metal, int ammo, int mana = 0) =>
    [
        new GoodAmount(Wood, wood),
        new GoodAmount(Ore, ore),
        new GoodAmount(Crystal, crystal),
        new GoodAmount(new DefinitionId("metal"), metal),
        new GoodAmount(new DefinitionId("ammo"), ammo),
        new GoodAmount(new DefinitionId("mana"), mana),
    ];
}
