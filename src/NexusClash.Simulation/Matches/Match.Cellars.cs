using NexusClash.Simulation.Buildings;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Goods;
using NexusClash.Simulation.Orders;
using NexusClash.Simulation.Units;
using NexusClash.Simulation.Weather;

namespace NexusClash.Simulation.Matches;

/// <summary>
/// Cellars under buildings (<see cref="DigCellars"/>): places for neighbours in a Storm, and food for the crew, which goes on working above. The hatch stays shut until the Storm is over,
/// so that nobody gets out before, whatever happens to the building.
/// </summary>
public sealed partial class Match
{
    /// <summary>True for a building that people go into or keep things in: only there does anybody dig, and not under a laboratory, which they carry on.</summary>
    public static bool CanHaveCellar(BuildingRecord building) =>
        building is { Expedition: null } && building.KnowHow?.Pit == null && building.Power?.Drive == null && (building.IsHq || building.Places > 0 || building.Housing > 0 || building.DepotRoom > 0 || building.FoodRoom > 0);

    /// <summary>True while nobody gets out of <paramref name="building"/>.</summary>
    internal bool IsHatchShut(BuildingState building) => building.KnowHow.HasCellar && PhaseFor(building.Side) == WeatherPhase.Storm;

    /// <summary>True for one that sits under a shut hatch.</summary>
    private bool IsShutIn(UnitState unit) => !unit.Inside.IsNone && _buildingsById.TryGetValue(unit.Inside, out BuildingState? building) && IsHatchShut(building);

    /// <summary>True for one inside whose food was carried down before the Storm: it eats from its Side's stores wherever they are, until the Storm is over.</summary>
    private bool EatsFromCellar(UnitState unit) =>
        _weather is { Phase: not WeatherPhase.Calm } && !unit.Inside.IsNone && _buildingsById.TryGetValue(unit.Inside, out BuildingState? building) && building.KnowHow.HasCellar;

    private OrderRejection DigCellar(SideId issuer, MatchOrder order)
    {
        OrderRejection rejection = ValidateOwnBuilding(issuer, order.Target, out BuildingState? building);
        if (rejection != OrderRejection.None)
        {
            return rejection;
        }

        if (LearnedEffect<DigCellars>(issuer) is not DigCellars rule)
        {
            return OrderRejection.NeedsTechnology;
        }

        if (!CanHaveCellar(Definitions.GetBuilding(building!.Definition)))
        {
            return OrderRejection.CannotHaveCellar;
        }

        if (building.KnowHow.CellarPlaces > 0)
        {
            return OrderRejection.HasCellar;
        }

        if (!building.IsOperational)
        {
            return OrderRejection.NotOperational;
        }

        GoodsContext at = new(building.Id, building.Position);
        if (!Goods.Available(issuer, at).Covers(rule.Cost))
        {
            return OrderRejection.NotAffordable;
        }

        ChargeForBuilding(issuer, at, rule.Cost);
        NoteBuiltIn(issuer, building.Id, rule.Cost);
        building.KnowHow.BeginCellar(rule.Places, rule.Seconds * TickRate.TicksPerSecond);
        return OrderRejection.None;
    }

    /// <summary>One tick of digging, which goes on under a building that works.</summary>
    private static void TickCellar(BuildingState building)
    {
        if (building.KnowHow.TicksDigging > 0 && building.IsStanding)
        {
            building.KnowHow.TicksDigging--;
        }
    }
}
