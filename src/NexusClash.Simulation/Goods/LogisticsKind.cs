namespace NexusClash.Simulation.Goods;

/// <summary>The logistics a Match mode can name. Zero is none of them, so that a mode without one is refused.</summary>
public enum LogisticsKind
{
    /// <summary>One Stockpile per Side that all its buildings share (<see cref="SideStockpiles"/>).</summary>
    SideStockpile = 1,
}
