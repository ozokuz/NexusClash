using NexusClash.Simulation.Definitions;

namespace NexusClash.Simulation.Goods;

/// <summary>
/// The only door to a match's Goods. Every charge and deposit names the Side and a
/// <see cref="GoodsContext"/>, so a logistics model with local inventories can replace the per-Side
/// Stockpile (<see cref="SideStockpiles"/>) without changing its callers.
/// </summary>
public interface ILogistics
{
    /// <summary>The Goods <paramref name="side"/> can use at <paramref name="context"/>.</summary>
    GoodAmounts Available(SideId side, GoodsContext context);

    /// <summary>How much of <paramref name="good"/> <paramref name="side"/> can use at <paramref name="context"/>; allocates nothing, unlike listing every Good.</summary>
    int Available(SideId side, GoodsContext context, DefinitionId good);

    /// <summary>True when <paramref name="side"/> holds at least <paramref name="cost"/> at <paramref name="context"/>.</summary>
    bool CanAfford(SideId side, GoodsContext context, GoodAmounts cost);

    /// <summary>Takes <paramref name="cost"/> from <paramref name="side"/> at <paramref name="context"/>, all or nothing; false and no change when unaffordable.</summary>
    bool TryCharge(SideId side, GoodsContext context, GoodAmounts cost);

    /// <summary>Takes <paramref name="amount"/> of <paramref name="good"/> from <paramref name="side"/> at <paramref name="context"/>; false and no change when it has less.</summary>
    bool TryCharge(SideId side, GoodsContext context, DefinitionId good, int amount);

    /// <summary>Gives <paramref name="amounts"/> to <paramref name="side"/> at <paramref name="context"/>; zero and negative amounts are ignored.</summary>
    void Deposit(SideId side, GoodsContext context, GoodAmounts amounts);

    /// <summary>Gives <paramref name="amount"/> of <paramref name="good"/> to <paramref name="side"/> at <paramref name="context"/>; zero or less is ignored.</summary>
    void Deposit(SideId side, GoodsContext context, DefinitionId good, int amount);
}
