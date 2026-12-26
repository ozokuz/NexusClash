using System.Collections.Generic;
using System.Numerics;
using NexusClash.Simulation.Buildings;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Economy;
using NexusClash.Simulation.Navigation;
using NexusClash.Simulation.Orders;
using NexusClash.Simulation.Units;

namespace NexusClash.Simulation.Matches;

/// <summary>
/// Buildings that fold up and open again elsewhere (<see cref="FoldBuildings"/>). A folded one is closed and stays where it was until its time is up, with its Claim, its crew, its recipe and its size.
/// Its new place isn't kept for it: when that has been taken it opens where it was, as it does when its Side has no such card any more. People in the way are waited for, once as long as folding takes.
/// </summary>
public sealed partial class Match
{
    private readonly List<BuildingFold> _folds = [];

    /// <summary>The move <paramref name="building"/> is folded up for; null when it isn't.</summary>
    internal BuildingFold? FoldOf(EntityId building) => _folds.Find(fold => fold.Building == building);

    private OrderRejection FoldBuilding(SideId side, MatchOrder order)
    {
        OrderRejection rejection = ValidateOwnBuilding(side, order.Target, out BuildingState? building);
        if (rejection != OrderRejection.None)
        {
            return rejection;
        }

        if (!order.Placement.Rotation.IsDefined())
        {
            return OrderRejection.InvalidOrder;
        }

        int seconds = FoldSecondsOf(side);
        if (seconds == 0)
        {
            return OrderRejection.NoSuchPatent;
        }

        if (!UsesClaim(building!))
        {
            return OrderRejection.CannotFold;
        }

        if (!building!.IsOperational || building.Works.IsClosed)
        {
            return OrderRejection.NotOperational;
        }

        rejection = CheckNewPlace(building, order.Placement);
        if (rejection != OrderRejection.None)
        {
            return rejection;
        }

        CloseFor(building, works => works.Close(seconds * TickRate.TicksPerSecond));
        _folds.Add(new BuildingFold(building.Id, order.Placement, 0));
        return OrderRejection.None;
    }

    /// <summary>How long folding takes <paramref name="side"/>: the least any card of its asks for, and 0 when none lets it fold.</summary>
    private int FoldSecondsOf(SideId side)
    {
        int least = 0;
        foreach (FoldBuildings fold in EffectsFor<FoldBuildings>(side))
        {
            least = least == 0 ? fold.Seconds : SimMath.Min(least, fold.Seconds);
        }

        return least;
    }

    private OrderRejection CheckNewPlace(BuildingState building, BuildPlacement placement)
    {
        BuildingRecord record = Definitions.GetBuilding(building.Definition);
        PlacementCheck check = CheckPlacement(building.Side, building.Definition, placement, PlacementPurpose.Move);
        PlacementRejection rejection = check.IsValid ? CheckPhysicalRoom(record, placement, check.Position) : check.Rejection;
        if (rejection != PlacementRejection.None)
        {
            return OrderRejections.From(rejection);
        }

        return ActiveRecipeOf(building) is FactoryRecipeRecord recipe && !CanRunAt(building.Definition, check.Position, BuildGrid.FootprintOf(record, placement.Rotation), recipe)
            ? OrderRejection.RecipeNeedsDeposit
            : OrderRejection.None;
    }

    /// <summary>In the last tick <paramref name="building"/> is closed: moves it if it was folded up for that. False when it has to stay folded because somebody stands in the way.</summary>
    private bool TryUnfold(BuildingState building)
    {
        int index = _folds.FindIndex(fold => fold.Building == building.Id);
        if (index < 0)
        {
            return true;
        }

        BuildingFold fold = _folds[index];
        int seconds = FoldSecondsOf(building.Side);
        if (seconds > 0 && CheckNewPlace(building, fold.To) == OrderRejection.None)
        {
            if (!TryClearPlace(building, fold.To))
            {
                if (fold.TicksWaited < seconds * TickRate.TicksPerSecond)
                {
                    _folds[index] = fold with { TicksWaited = fold.TicksWaited + 1 };
                    return false;
                }
            }
            else
            {
                MoveTo(building, fold.To);
            }
        }

        _folds.RemoveAt(index);
        return true;
    }

    /// <summary>Finds places for the Team's idle Units on the new ground; false when anybody else stands there, or one has nowhere to go.</summary>
    private bool TryClearPlace(BuildingState building, BuildPlacement placement) => TryClearPlace(building.Side, Definitions.GetBuilding(building.Definition), placement);

    private bool TryClearPlace(SideId side, BuildingRecord record, BuildPlacement placement)
    {
        Vector2 half = BuildGrid.FootprintOf(record, placement.Rotation) * 0.5f;
        SiteArea area = new(GroundCenterOf(record, placement), half.X, half.Y, Definitions.Rules.PlacementUnitClearancePadding);
        return SortUnitsOnSite(side, area)
            && !_units.Exists(unit => unit.IsAlive && IsOnFootprint(unit, area) && !_unitsToStepOff.Contains(unit))
            && TryFindStepOffPlaces(side, area);
    }

    /// <summary>Stands <paramref name="building"/> at <paramref name="placement"/>, with everything in it: its Goods, its lines, its part in the power network and its people.</summary>
    internal void MoveTo(BuildingState building, BuildPlacement placement)
    {
        SendCartsOff(building.Id);
        BuildingRecord record = Definitions.GetBuilding(building.Definition);
        building.MoveTo(placement, GroundCenterOf(record, placement), BuildGrid.FootprintOf(record, placement.Rotation));
        ForgetBuildingIndex();
        _stores?.MoveTo(building.Id, building.Position);
        Fog.ForgetWhere(building);
        BuildOverStakes(building);
        BuildOverRoads(building.NavFootprint);
        Pathfinder.SetFootprint(building.Id, building.NavFootprint);
        Pathfinder.ApplyChanges();
        SendUnitsOffSite();
        foreach (UnitState unit in _unitsInside)
        {
            unit.Position = unit.Inside == building.Id ? building.Position : unit.Position;
        }

        foreach (UnitState unit in _units)
        {
            if (unit.IsAlive && unit.Gathering is { } job && job.Station == building.Id)
            {
                FollowStation(unit, job);
            }
        }

        FollowCharger(building);
    }

    /// <summary>Has a Worker whose Station moved bring its cargo there, or look for a Deposit near it.</summary>
    private void FollowStation(UnitState worker, GatheringState job)
    {
        if (job.HasCargo || job.IsOneTimeDelivery || !job.Pile.IsNone || !job.StationAfterUnload.IsNone)
        {
            if (job.Phase is GatheringPhase.Unloading or GatheringPhase.MovingToStation or GatheringPhase.Idle)
            {
                StartMovingToStation(worker);
            }
        }
        else
        {
            MoveToNextDepositOrIdle(worker);
        }
    }

    private void DropFoldsOfLostBuildings() => _folds.RemoveAll(fold => !_buildingsById.TryGetValue(fold.Building, out BuildingState? building) || !building.IsAlive);

    private void WalkFolds(IStateWalker walker)
    {
        if (HasCards)
        {
            WalkList<BuildingFold>(walker, _folds, fold => BuildingFold.Walk(walker, fold));
        }
    }
}
