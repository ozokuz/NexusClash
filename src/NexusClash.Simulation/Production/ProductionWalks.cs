using NexusClash.Simulation.Goods;
using NexusClash.Simulation.Matches;

namespace NexusClash.Simulation.Production;

/// <summary>Walks shared by the factory states.</summary>
internal static class ProductionWalks
{
    public static void Walk(IStateWalker walker, ref GoodAmounts amounts)
    {
        walker.Walk(ref amounts.Wood);
        walker.Walk(ref amounts.Ore);
        walker.Walk(ref amounts.Crystal);
        walker.Walk(ref amounts.Metal);
        walker.Walk(ref amounts.Ammo);
    }
}
