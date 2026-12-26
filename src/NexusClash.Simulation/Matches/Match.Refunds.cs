using NexusClash.Simulation.Buildings;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Goods;

namespace NexusClash.Simulation.Matches;

/// <summary>What a Side gets back of what a building cost it.</summary>
public sealed partial class Match
{
    /// <summary>Puts <paramref name="fraction"/> of the building's cost, or of what was brought to a site that is paid that way, and of what making it Bigger did, each Good rounded down, back into its Side's Goods there, and of a site as much of its Credits.</summary>
    private void Refund(BuildingState building, float fraction)
    {
        GoodsContext at = new(building.Id, building.Position);
        RefundShare(building.Side, at, PaidFor(building), fraction);
        RefundShare(building.Side, at, PaidToEnlarge(building), fraction);
        if (building.IsUnderConstruction)
        {
            // Once it is finished its Hero is there for good, and that was the price.
            BooksOf(building.Side)?.Receive(Lowered(Economy.Credits.Of(Definitions.GetBuilding(building.Definition).Credits), (int)SimMath.Round(fraction * 1000f)));
        }
    }

    /// <summary>Gives <paramref name="fraction"/> of <paramref name="cost"/>, each Good rounded down, to <paramref name="side"/>.</summary>
    private void RefundShare(SideId side, GoodsContext at, GoodAmounts cost, float fraction)
    {
        foreach (GoodAmount amount in cost)
        {
            // It may have been bought, and taking a building back must not make it the Side's own.
            NoteArrival(side, amount.Good, RoundDown(amount.Amount * fraction), made: false);
            Goods.Deposit(side, at, amount.Good, RoundDown(amount.Amount * fraction));
        }
    }

    private static int RoundDown(float value) => (int)SimMath.Floor(value);
}
