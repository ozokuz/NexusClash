namespace NexusClash.Simulation.Goods;

/// <summary>The logistics a Match mode can name. Zero is none of them, so that a mode without one is refused.</summary>
public enum LogisticsKind
{
    /// <summary>One Stockpile per Side that all its buildings share (<see cref="SideStockpiles"/>).</summary>
    SideStockpile = 1,

    /// <summary>The same Stockpile, but what a building makes or takes in costs Freight on its way there (<see cref="Definitions.FreightRecord"/>).</summary>
    FreightedStockpile = 2,

    /// <summary>No Stockpile: Goods lie in the trays of buildings, in the HQ and Depots and at Construction sites, and somebody carries them between those (<see cref="LocalStores"/>).</summary>
    LocalStores = 3,
}
