using NexusClash.Simulation.Matches;

namespace NexusClash.Simulation.Economy;

/// <summary>A building its Side offers for sale with the Claim under it, for <paramref name="Price"/> whole Credits. Everybody sees it, and any other Side can take it.</summary>
public readonly record struct BuildingOffer(EntityId Building, int Price)
{
    internal static BuildingOffer Walk(IStateWalker walker, BuildingOffer offer)
    {
        int building = offer.Building.Value;
        int price = offer.Price;
        walker.Walk(ref building);
        walker.Walk(ref price);
        return new BuildingOffer(new EntityId(building), price);
    }
}
