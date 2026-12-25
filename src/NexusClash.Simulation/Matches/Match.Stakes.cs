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
/// Stakes: a Worker walks to a place and sets one, which keeps the place and a Claim for its Side. When the Side can pay, that Worker
/// starts the building at once; otherwise the stake waits for it. Everything is checked again when the Worker gets there, and Sides
/// act in Seat order, so of two stakes on one spot in one tick the first Seat's stands. A stake nobody built on expires: it stays
/// up and its Side may still build there, but from then on any Worker may pull it out.
/// </summary>
public sealed partial class Match
{
    private readonly List<StakeState> _stakes = new();

    /// <summary>The Workers under way to a stake, in Unit id order; each leaves with its Order.</summary>
    private readonly List<StakeErrand> _stakeErrands = new();

    /// <summary>Every stake in the ground, in entity-id order.</summary>
    public IReadOnlyList<StakeState> Stakes => _stakes;

    public bool TryGetStake(EntityId id, [System.Diagnostics.CodeAnalysis.NotNullWhen(true)] out StakeState? stake)
    {
        stake = _stakes.Find(each => each.Id == id);
        return stake != null;
    }

    /// <summary>True once <paramref name="stake"/> is anyone's to pull out.</summary>
    public bool IsExpired(StakeState stake)
    {
        System.ArgumentNullException.ThrowIfNull(stake);
        return _tick >= stake.ExpiresAt;
    }

    /// <summary>What Worker <paramref name="unit"/> is under way to do about a stake; null when nothing.</summary>
    internal StakeErrand? StakeErrandOf(EntityId unit)
    {
        int index = _stakeErrands.FindIndex(errand => errand.Unit == unit);
        return index < 0 ? null : _stakeErrands[index];
    }

    private OrderOutcome SubmitSetStake(SideId issuer, MatchOrder order, OrderTag tag)
    {
        OrderRejection rejection = ResolveOwnUnits(issuer, order, out List<UnitState> units);
        if (rejection == OrderRejection.None)
        {
            rejection = LandRules == null || !order.Placement.Rotation.IsDefined() ? OrderRejection.InvalidOrder
                : order.Definition is not DefinitionId building || !Definitions.HasBuilding(building) ? OrderRejection.InvalidBuildingType
                : OrderRejections.From(CheckStake(issuer, building, order.Placement, units));
        }

        if (rejection == OrderRejection.None)
        {
            BuildingRecord record = Definitions.GetBuilding(order.Definition!.Value);
            NavFootprint ground = new(GroundCenterOf(record, order.Placement), BuildGrid.FootprintOf(record, order.Placement.Rotation));
            rejection = SendToStake(units, ground, unit => new StakeErrand(unit, record.Id, order.Placement, EntityId.None));
        }

        return AnswerStakeOrder(order, tag, rejection);
    }

    private OrderOutcome SubmitPullStake(SideId issuer, MatchOrder order, OrderTag tag)
    {
        OrderRejection rejection = ResolveOwnUnits(issuer, order, out List<UnitState> units);
        if (rejection == OrderRejection.None)
        {
            rejection = !TryGetStake(order.Target, out StakeState? stake) ? OrderRejection.InvalidTarget
                : !MayPull(issuer, stake) ? OrderRejection.StakeStillHeld
                : SendToStake(units, new NavFootprint(stake.Position, stake.Footprint), unit => new StakeErrand(unit, default, default, stake.Id));
        }

        return AnswerStakeOrder(order, tag, rejection);
    }

    private static OrderOutcome AnswerStakeOrder(MatchOrder order, OrderTag tag, OrderRejection rejection) => rejection == OrderRejection.None
        ? new OrderOutcome(tag, order.Kind, OrderRejection.None, Accepted: 1)
        : OrderOutcome.Refuse(tag, order.Kind, rejection, order.Units.Count);

    /// <summary>Its own Side may pull out a stake whenever it likes, everybody else once it has expired.</summary>
    private bool MayPull(SideId side, StakeState stake) => stake.Side == side || IsExpired(stake);

    /// <summary>
    /// Whether <paramref name="side"/> could stake <paramref name="definition"/> at <paramref name="placement"/> now: a free place for
    /// it, and a Claim that neither a stake, a building nor another Worker under way to set a stake takes up.
    /// </summary>
    public PlacementCheck CheckStake(SideId side, DefinitionId definition, BuildPlacement placement) =>
        CheckPlacement(side, definition, placement, PlacementPurpose.Stake);

    /// <summary><see cref="CheckStake(SideId, DefinitionId, BuildPlacement)"/>, where a Claim that one of <paramref name="sent"/> was to use is free again.</summary>
    private PlacementRejection CheckStake(SideId side, DefinitionId definition, BuildPlacement placement, List<UnitState> sent)
    {
        PlacementCheck check = CheckStake(side, definition, placement);
        if (!check.IsValid)
        {
            return check.Rejection;
        }

        int promised = 0;
        foreach (StakeErrand errand in _stakeErrands)
        {
            if (!errand.IsPull && _unitsById[errand.Unit].Side == side && !sent.Exists(unit => unit.Id == errand.Unit))
            {
                promised++;
            }
        }

        return ClaimsInUseOf(side) + promised < ClaimsOf(side)
            ? CheckPhysicalRoom(Definitions.GetBuilding(definition), placement, check.Position)
            : PlacementRejection.NoClaimFree;
    }

    /// <summary>What Claims and stakes say about a building of <paramref name="side"/> on a place that is free otherwise.</summary>
    private PlacementRejection CheckLand(SideId side, BuildingRecord record, Vector3 position, float halfX, float halfZ, PlacementPurpose purpose)
    {
        if (_land.Length == 0)
        {
            return PlacementRejection.None;
        }

        bool own = false;
        foreach (StakeState stake in _stakes)
        {
            if (stake.Overlaps(position, halfX, halfZ))
            {
                if (stake.Side != side || purpose == PlacementPurpose.Stake)
                {
                    return PlacementRejection.Staked;
                }

                own = true;
            }
        }

        NavFootprint ground = new(position, new Vector2(halfX * 2f, halfZ * 2f));
        if (purpose != PlacementPurpose.Cell && !KeepsWaysOpen(ground, KnownSolids(side), building => Fog.HasDiscovered(side, building.Id)))
        {
            return PlacementRejection.ClosesLastWay;
        }

        return purpose switch
        {
            PlacementPurpose.Stake when !record.NeedsClaim => PlacementRejection.InvalidBuildingType,
            PlacementPurpose.Stake when ClaimsInUseOf(side) >= ClaimsOf(side) => PlacementRejection.NoClaimFree,
            PlacementPurpose.Site when record.NeedsClaim && !own => PlacementRejection.NeedsStake,
            _ => PlacementRejection.None,
        };
    }

    /// <summary>Takes out every stake of <paramref name="side"/> that <paramref name="ground"/> covers: a building stands there now.</summary>
    private void BuildOverStakes(SideId side, NavFootprint ground) =>
        _stakes.RemoveAll(stake => stake.Side == side && stake.Overlaps(ground.Center, ground.Size.X * 0.5f, ground.Size.Y * 0.5f));

    /// <summary>Sends the one of <paramref name="units"/> nearest <paramref name="ground"/> that can build and get there.</summary>
    private OrderRejection SendToStake(List<UnitState> units, NavFootprint ground, System.Func<EntityId, StakeErrand> errand)
    {
        List<UnitState> able = units.FindAll(unit => unit.Builder != null);
        if (able.Count == 0)
        {
            return OrderRejection.CannotBuild;
        }

        able.Sort((a, b) =>
        {
            int byDistance = SimMath.LengthSquared(a.Position - ground.Center).CompareTo(SimMath.LengthSquared(b.Position - ground.Center));
            return byDistance != 0 ? byDistance : a.Id.CompareTo(b.Id);
        });
        foreach (UnitState unit in able)
        {
            bool inReach = IsWithinReach(unit, ClosestEdgePoint(ground.Center, ground.Size, unit.Position), InteractionReachOf(unit));
            Vector3[]? path = null;
            Vector3 point = unit.Position;
            if (!inReach && !TryFindInteractionPoint(unit, ground.Center, ground.Size, InteractionReachOf(unit), out point, out path))
            {
                continue;
            }

            ClearOrders(unit);
            unit.Queue.Clear();
            _stakeErrands.Add(errand(unit.Id));
            _stakeErrands.Sort((a, b) => a.Unit.CompareTo(b.Unit));
            if (inReach)
            {
                unit.Mover.Stop(this);
            }
            else
            {
                unit.Mover.TryMoveToValidated(this, point, path, Definitions.Rules.WorkerStopDistance);
            }

            return OrderRejection.None;
        }

        return OrderRejection.DestinationUnreachable;
    }

    private void DropStakeErrand(EntityId unit)
    {
        if (_stakeErrands.Count > 0)
        {
            _stakeErrands.RemoveAll(errand => errand.Unit == unit);
        }
    }

    private bool HasStakeErrand(EntityId unit) => _stakeErrands.Count > 0 && StakeErrandOf(unit) != null;

    /// <summary>One tick of a Worker under way to a stake: it walks on, or does what it came for, or gives up when that can't be done any more.</summary>
    private void TickStakeErrand(UnitState unit)
    {
        if (_stakeErrands.Count == 0 || StakeErrandOf(unit.Id) is not StakeErrand errand)
        {
            return;
        }

        if (!TryGetErrandGround(errand, out NavFootprint ground))
        {
            EndStakeErrand(unit);
            return;
        }

        float reach = InteractionReachOf(unit);
        if (IsWithinReach(unit, ClosestEdgePoint(ground.Center, ground.Size, unit.Position), reach))
        {
            EndStakeErrand(unit);
            if (errand.IsPull)
            {
                PullStake(unit.Side, errand.Stake);
            }
            else
            {
                SetStake(unit, errand, ground);
            }

            return;
        }

        if (unit.Mover.IsMoving || unit.RepathCooldown > 0f)
        {
            return;
        }

        unit.RepathCooldown = Definitions.Rules.WorkerRepathSeconds;
        if (TryFindInteractionPoint(unit, ground.Center, ground.Size, reach, out Vector3 point, out Vector3[]? path))
        {
            unit.Mover.TryMoveToValidated(this, point, path, Definitions.Rules.WorkerStopDistance);
        }
        else
        {
            EndStakeErrand(unit);
        }
    }

    private bool TryGetErrandGround(StakeErrand errand, out NavFootprint ground)
    {
        if (errand.IsPull)
        {
            bool stands = TryGetStake(errand.Stake, out StakeState? stake);
            ground = stands ? new NavFootprint(stake!.Position, stake.Footprint) : default;
            return stands;
        }

        BuildingRecord record = Definitions.GetBuilding(errand.Building);
        ground = new NavFootprint(GroundCenterOf(record, errand.Placement), BuildGrid.FootprintOf(record, errand.Placement.Rotation));
        return true;
    }

    private void EndStakeErrand(UnitState unit)
    {
        DropStakeErrand(unit.Id);
        unit.Mover.Stop(this);
    }

    private void PullStake(SideId side, EntityId id)
    {
        if (TryGetStake(id, out StakeState? stake) && MayPull(side, stake))
        {
            _stakes.Remove(stake);
        }
    }

    /// <summary>Sets the stake <paramref name="worker"/> came for when that is still possible, and starts its building when the Side can pay for it.</summary>
    private void SetStake(UnitState worker, StakeErrand errand, NavFootprint ground)
    {
        PlacementCheck check = CheckStake(worker.Side, errand.Building, errand.Placement);
        if (!check.IsValid || CheckPhysicalRoom(Definitions.GetBuilding(errand.Building), errand.Placement, check.Position) != PlacementRejection.None)
        {
            return;
        }

        _stakes.Add(new StakeState(AllocateId(), worker.Side, errand.Building, ground, _tick + (LandRules!.StakeSeconds * TickRate.TicksPerSecond)));
        if (PlaceSite(worker.Side, errand.Building, errand.Placement, out EntityId site) == PlacementRejection.None)
        {
            Build(worker.Id, site);
        }
    }
}
