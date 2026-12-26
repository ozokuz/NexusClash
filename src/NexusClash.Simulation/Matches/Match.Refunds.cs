using NexusClash.Simulation.Buildings;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Goods;

namespace NexusClash.Simulation.Matches;

/// <summary>What a Side gets back of what a building cost it.</summary>
public sealed partial class Match
{
    /// <summary>What <paramref name="building"/> costs or did cost its Side.</summary>
    internal GoodAmounts BillOf(BuildingState building) => building.KnowHow.Bill ?? Definitions.GetBuilding(building.Definition).Cost;

    /// <summary>What <paramref name="record"/> would cost <paramref name="side"/> if it placed one now.</summary>
    private GoodAmounts BillFor(SideId side, BuildingRecord record) => HasKnowHow
        ? BuildBill.For(record, Goods.Available(side, GoodsContext.SideWide), Definitions, ResearchOf(side)?.Patterns, CountForPattern(side, record.Id)) : record.Cost;

    /// <summary>Puts <paramref name="fraction"/> of the building's cost, or of what was brought to a site that is paid that way, and of what making it Bigger did, each Good rounded down, back into its Side's Goods there, and of a site as much of its Credits.</summary>
    private void Refund(BuildingState building, float fraction)
    {
        GoodsContext at = new(building.Id, building.Position);
        RefundShare(building.Side, building.Id, at, PaidFor(building), fraction);
        RefundShare(building.Side, building.Id, at, PaidToUpgrade(building), fraction);
        if (building.IsUnderConstruction)
        {
            // Once it is finished its Hero is there for good, and that was the price.
            BooksOf(building.Side)?.Receive(Lowered(Economy.Credits.Of(Definitions.GetBuilding(building.Definition).Credits), (int)SimMath.Round(fraction * 1000f)));
        }
    }

    /// <summary>Gives <paramref name="fraction"/> of <paramref name="cost"/>, each Good rounded down, to <paramref name="side"/>.</summary>
    /// <param name="building">What it was built into; none when it paid for something else.</param>
    private void RefundShare(SideId side, EntityId building, GoodsContext at, GoodAmounts cost, float fraction)
    {
        foreach (GoodAmount amount in cost)
        {
            NoteBroughtBack(side, building, amount.Good, RoundDown(amount.Amount * fraction));
            LeaveAt(side, at, amount.Good, RoundDown(amount.Amount * fraction));
        }
    }

    /// <summary>Gives <paramref name="amount"/> of <paramref name="good"/> to <paramref name="side"/> where it is: into its Stockpile or the Depot that serves the place, or as a crate on the ground when none does.</summary>
    private void LeaveAt(SideId side, GoodsContext at, DefinitionId good, int amount)
    {
        if (_stores is not LocalStores stores)
        {
            Goods.Deposit(side, at, good, amount);
            return;
        }

        if (amount <= 0 || (stores.DepotServing(side, at.Location) is BuildingStores depot && stores.TryPayBack(side, depot.Building, good, amount)))
        {
            return;
        }

        GoodAmounts left = [new GoodAmount(good, amount)];
        stores.Note(GoodsFlow.Deposited, left);
        Spill(left, at.Location);
    }

    private static int RoundDown(float value) => (int)SimMath.Floor(value);
}
