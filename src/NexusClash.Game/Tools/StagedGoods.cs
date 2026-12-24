using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Goods;

namespace NexusClash.Tools;

/// <summary>Amounts of the shipped Goods for staged screenshots.</summary>
internal static class StagedGoods
{
    public static GoodAmounts Of(int wood, int ore, int crystal, int metal, int ammo) =>
    [
        new GoodAmount(new DefinitionId("wood"), wood),
        new GoodAmount(new DefinitionId("ore"), ore),
        new GoodAmount(new DefinitionId("crystal"), crystal),
        new GoodAmount(new DefinitionId("metal"), metal),
        new GoodAmount(new DefinitionId("ammo"), ammo),
    ];
}
