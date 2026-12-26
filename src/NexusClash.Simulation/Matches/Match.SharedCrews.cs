using System.Collections.Generic;
using System.Linq;
using NexusClash.Simulation.Buildings;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Goods;
using NexusClash.Simulation.Orders;
using NexusClash.Simulation.Production;
using NexusClash.Simulation.Units;

namespace NexusClash.Simulation.Matches;

/// <summary>
/// Two buildings with one crew, for a Side that may tie them (<see cref="ShareCrews"/>). One of the pair works and the other rests, which wants no power either, so two that run without people share
/// one supply of it in the same way. When the one at work has had nothing to work on for a while and the other could begin at once, they change places and the crew walks over.
/// An Order to crew either of them is one for the building at work.
/// </summary>
public sealed partial class Match
{
    /// <summary>The building <paramref name="building"/> is tied to; null for none.</summary>
    internal BuildingState? PartnerOf(BuildingState building) =>
        building.KnowHow.PartnerOrNull is EntityId partner && _buildingsById.TryGetValue(partner, out BuildingState? other) && other.IsAlive ? other : null;

    /// <summary>The one of a tied pair where the crew works now; <paramref name="building"/> itself when it is in none.</summary>
    private BuildingState WhereCrewWorks(BuildingState building) => building.KnowHow.RestsForPartner && PartnerOf(building) is BuildingState other ? other : building;

    private OrderRejection ShareCrew(SideId issuer, MatchOrder order)
    {
        OrderRejection rejection = ValidateOwnBuilding(issuer, order.Target, out BuildingState? building);
        if (rejection != OrderRejection.None)
        {
            return rejection;
        }

        EntityId other = new(order.Value);
        if (LinkRuleOf(building!) != null)
        {
            return JoinEnds(issuer, building!, other);
        }

        if (building!.KnowHow.Partner == other)
        {
            return OrderRejection.AlreadySet;
        }

        if (other.IsNone)
        {
            Untie(building);
            return OrderRejection.None;
        }

        if (EffectsFor<ShareCrews>(issuer).FirstOrDefault() is not ShareCrews rule)
        {
            return OrderRejection.NeedsTechnology;
        }

        rejection = ValidateOwnBuilding(issuer, other, out BuildingState? partner);
        if (rejection != OrderRejection.None)
        {
            return rejection;
        }

        if (!CanShareCrew(building, partner!, rule))
        {
            return OrderRejection.CannotShareCrew;
        }

        bool partnerWorks = _places.CrewOf(building.Id) == 0 && _places.CrewOf(partner!.Id) > 0;
        (BuildingState at, BuildingState rests) = partnerWorks ? (partner!, building) : (building, partner!);
        if (IsHatchShut(rests) && _places.CrewOf(rests.Id) > 0)
        {
            return OrderRejection.HatchShut;
        }

        Untie(building);
        Untie(partner!);
        at.KnowHow.Tie(rests.Id, rests: false);
        rests.KnowHow.Tie(at.Id, rests: true);
        SendCrewOver(rests, at);
        return OrderRejection.None;
    }

    /// <summary>Whether one crew could serve both: they make things, are finished and near each other, and both take people or neither does. What makes power can't rest for somebody else.</summary>
    internal bool CanShareCrew(BuildingState building, BuildingState other, ShareCrews rule) =>
        building != other && building.Side == other.Side && MakesThings(building) && MakesThings(other) && CrewOf(building) == null == (CrewOf(other) == null)
        && DistanceBetweenEdges(building, other) <= rule.ReachCells * BuildGrid.CellSize;

    private bool MakesThings(BuildingState building) =>
        building.IsStanding && (building.ProductionBuilding != null || building.AutomaticFactory != null) && !IsGenerator(building);

    /// <summary>Each of a pair has a crew of its own again; the one that worked keeps the people.</summary>
    private void Untie(BuildingState building)
    {
        if (building.KnowHow.PartnerOrNull is not EntityId partner)
        {
            return;
        }

        building.KnowHow.Tie(EntityId.None, rests: false);
        _buildingsById.GetValueOrDefault(partner)?.KnowHow.Tie(EntityId.None, rests: false);
    }

    /// <summary>Once a second, each crew that has had nothing to do for long enough goes where it has.</summary>
    private void TickSharedCrews()
    {
        if (Mode.Research == null || _tick % TickRate.TicksPerSecond != 0)
        {
            return;
        }

        foreach (BuildingState building in _buildings)
        {
            if (building.KnowHow is not { PartnerOrNull: not null, RestsForPartner: false } || PartnerOf(building) is not BuildingState partner)
            {
                continue;
            }

            if (HasWorkNow(building) || StopOn(building) != null)
            {
                building.KnowHow.TicksIdle = 0;
                continue;
            }

            building.KnowHow.TicksIdle += TickRate.TicksPerSecond;
            if (EffectsFor<ShareCrews>(building.Side).FirstOrDefault() is ShareCrews rule && building.KnowHow.TicksIdle >= TicksOf(rule.WaitSeconds) && !IsHatchShut(building) && !partner.IsClosedToUnits && HasWorkNow(partner))
            {
                building.KnowHow.Tie(partner.Id, rests: true);
                partner.KnowHow.Tie(building.Id, rests: false);
                SendCrewOver(building, partner);
            }
        }
    }

    /// <summary>True when <paramref name="building"/> is in the middle of something, or could begin at once if it had a crew.</summary>
    private bool HasWorkNow(BuildingState building)
    {
        if (!IsOpen(building))
        {
            return false;
        }

        if (building.ProductionBuilding is ProductionBuildingState queue)
        {
            return !queue.IsPaused && (queue.HasActiveBuild || (queue.Waiting.Count > 0 && Definitions.GetUnit(queue.Waiting[0]) is UnitRecord next && HasRoomFor(building.Side, next.HalfPlaces)
                && HasAll(building, new GoodsContext(building.Id, building.Position), next.BuildCost)));
        }

        return building.AutomaticFactory is AutomaticFactoryState { IsPaused: false, IsSwitching: false } cycle && ActiveRecipeOf(building) is FactoryRecipeRecord recipe
            && (cycle.IsProducing || (HasRoomForBatch(building, recipe)
                && HasAll(building, new GoodsContext(building.Id, building.Position) { Reach = GoodsReach.InTray }, InputsOf(building, recipe).Times(TimesOf(building)))));
    }

    private bool HasAll(BuildingState building, GoodsContext at, GoodAmounts goods)
    {
        foreach (GoodAmount amount in goods)
        {
            if (Goods.Available(building.Side, at, amount.Good) < amount.Amount)
            {
                return false;
            }
        }

        return true;
    }

    /// <summary>The crew of <paramref name="from"/>, with those on their way there or out for a meal, goes to <paramref name="to"/>. Whoever can't work or finds no place there goes back to what it did before.</summary>
    private void SendCrewOver(BuildingState from, BuildingState to)
    {
        int free = PlacesOf(to) - _places.CrewOf(to.Id) - CountGoingToCrew(to.Id);
        foreach (UnitState unit in UnitsInsideOf(from.Id))
        {
            if (!unit.IsOfCrew)
            {
                continue;
            }

            LeaveBuilding(unit, from);
            if (free > 0 && StartCrew(unit, to.Id) == OrderRejection.None)
            {
                free--;
            }
            else
            {
                GoBackToWork(unit);
            }
        }

        foreach (UnitState unit in _units)
        {
            if (unit.Crewing == from.Id)
            {
                bool goes = free > 0 && StartCrew(unit, to.Id) == OrderRejection.None;
                free -= goes ? 1 : 0;
                if (!goes)
                {
                    unit.Crewing = EntityId.None;
                    unit.Mover.Stop(this);
                }
            }
            else if (unit.NeedTrip is NeedTrip trip && trip.Crew == from.Id)
            {
                trip.Crew = free > 0 && CanCrew(unit.Definition, to) == OrderRejection.None ? to.Id : EntityId.None;
                free -= trip.Crew.IsNone ? 0 : 1;
            }
        }
    }
}
