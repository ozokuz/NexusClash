using System.Linq;
using NexusClash.Simulation.Buildings;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Economy;
using NexusClash.Simulation.Orders;
using NexusClash.Simulation.Units;

namespace NexusClash.Simulation.Matches;

/// <summary>Buildings that a Side chose to run without a crew (<see cref="RunWithoutCrew"/>). The choice is kept on the card, and counts while the building belongs to a Side the card works for.</summary>
public sealed partial class Match
{
    /// <summary>True for a building that somebody works in: a factory of either kind.</summary>
    private static bool MayRunWithoutCrew(BuildingRecord building) => building.IsAutomaticFactory || building.Produces.Count > 0;

    /// <summary>True while a card runs <paramref name="building"/> at full speed with nobody inside.</summary>
    internal bool RunsByItself(BuildingState building)
    {
        foreach (CardInPlay card in _cards)
        {
            if (card.Chosen.Contains(building.Id) && WorksFor(card, building.Side))
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>Has the card <paramref name="order"/> names run its building, whose crew comes out and goes back to work, or no longer. The Side may choose again as often as it likes.</summary>
    private OrderRejection ChooseBuilding(SideId side, MatchOrder order)
    {
        int index = _cards.FindIndex(card => card.Card == order.Definition && WorksFor(card, side));
        if (index < 0 || CardRecordOf(_cards[index].Card).EffectOf<RunWithoutCrew>() is not RunWithoutCrew run)
        {
            return OrderRejection.NoSuchPatent;
        }

        if (!_buildingsById.TryGetValue(order.Target, out BuildingState? building) || !building.IsAlive || OwnerOf(building.Side) != OwnerOf(side))
        {
            return building?.IsAlive == true && Fog.HasDiscovered(side, building.Id) ? OrderRejection.NotOwned : OrderRejection.InvalidTarget;
        }

        CardInPlay card = _cards[index];
        bool isChosen = card.Chosen.Contains(building.Id);
        if (isChosen == (order.Value != 0))
        {
            return OrderRejection.AlreadySet;
        }

        if (isChosen)
        {
            _cards[index] = card with { Chosen = [.. card.Chosen.Where(id => id != building.Id)] };
            return OrderRejection.None;
        }

        if (!MayRunWithoutCrew(Definitions.GetBuilding(building.Definition)))
        {
            return OrderRejection.NothingToAffect;
        }

        if (card.Chosen.Count >= run.Buildings)
        {
            return OrderRejection.NoMoreBuildings;
        }

        _cards[index] = card with { Chosen = [.. card.Chosen, building.Id] };
        EndStrikesOn(building);
        foreach (UnitState unit in UnitsInsideOf(building.Id))
        {
            if (CrewMemberOf(building, unit.Definition) != null)
            {
                LeaveBuilding(unit, building);
            }
        }

        return OrderRejection.None;
    }

    private void EndStrikesOn(BuildingState building)
    {
        foreach (CardInPlay card in _cards.ToArray())
        {
            if (card.Target.Building == building.Id && CardRecordOf(card.Card).EffectOf<StopWork>() != null)
            {
                EndCard(card.Id);
            }
        }
    }

    /// <summary>Forgets chosen buildings that are gone or now belong to a Side <paramref name="card"/> doesn't work for, which makes room for others.</summary>
    private CardInPlay WithoutLostBuildings(CardInPlay card)
    {
        return card.Chosen.All(IsStillOurs) ? card : card with { Chosen = [.. card.Chosen.Where(IsStillOurs)] };

        bool IsStillOurs(EntityId id) => _buildingsById.TryGetValue(id, out BuildingState? building) && building.IsAlive && WorksFor(card, building.Side);
    }
}
