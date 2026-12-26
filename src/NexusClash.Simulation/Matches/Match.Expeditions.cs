using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using NexusClash.Simulation.Buildings;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Goods;
using NexusClash.Simulation.Movement;
using NexusClash.Simulation.Orders;
using NexusClash.Simulation.Research;
using NexusClash.Simulation.Units;

namespace NexusClash.Simulation.Matches;

/// <summary>
/// The Field Laboratory (<see cref="ExpeditionRecord"/>): its crew looks at the nearest strange place for samples, which lie there until somebody carries them off. The two of them can pack it and carry it on,
/// with the samples in the hands of the first. The first walks and the second goes where he goes; when either lets go, it is set up where they are.
/// </summary>
public sealed partial class Match
{
    /// <summary>How far behind the first of its carriers the second walks, in metres.</summary>
    private const float SecondCarrierBehind = 1.7f;

    /// <summary>How far from where they let go of it a laboratory may be set up, in cells of the Build grid.</summary>
    private const int SetUpCells = 16;

    /// <summary>In the order they were packed.</summary>
    private readonly List<LaboratoryOnTheWay> _laboratoriesOnTheWay = [];

    internal IReadOnlyList<LaboratoryOnTheWay> LaboratoriesOnTheWay => _laboratoriesOnTheWay;

    private bool LooksAtPlace(BuildingState building) => Definitions.GetBuilding(building.Definition).Expedition is ExpeditionRecord expedition
        && (building.Learning.IsPacking || StrangePlaceNear(building, expedition) != null);

    /// <summary>The strange place that those in <paramref name="building"/> look at: the nearest in reach where they don't know that anybody has been.</summary>
    internal StrangePlace? StrangePlaceNear(BuildingState building, ExpeditionRecord expedition)
    {
        StrangePlace? nearest = null;
        float least = expedition.Reach;
        foreach (StrangePlace place in _strangePlaces)
        {
            float distance = DistanceToEdge(building, place.Position);
            if (!place.IsTaken && place.IsKnownTo(building.Side) && (distance < least || (nearest == null && distance <= least)))
            {
                (nearest, least) = (place, distance);
            }
        }

        return nearest;
    }

    private void TickExpedition(BuildingState building, ExpeditionRecord expedition)
    {
        LearningState state = building.Learning;
        if (state.IsPacking)
        {
            TickPacking(building, expedition);
            return;
        }

        if (StrangePlaceNear(building, expedition) is not StrangePlace place)
        {
            (state.Place, state.Surveyed) = (0, 0f);
            return;
        }

        if (state.Place != place.Number)
        {
            (state.Place, state.Surveyed) = (place.Number, 0f);
        }

        state.Surveyed += WorkSpeedOf(building);
        if (state.Surveyed < expedition.Seconds)
        {
            return;
        }

        SampleRecord samples = Mode.Research!.Samples!;
        int found = StrangePlaceOf(place.Kind)!.Samples;
        int side = 1 << (int)building.Side;
        _strangePlaces[_strangePlaces.FindIndex(other => other.Number == place.Number)] = place with { IsTaken = true, TakenKnownBy = side };
        (state.Place, state.Surveyed) = (0, 0f);
        _stores!.Bring(building.Side, new GoodsContext(building.Id, building.Position) { Reach = GoodsReach.Building }, samples.Good, found, GoodsFlow.Found);
        _tickEvents.Add(new KnowledgeGained(_tick, building.Side, building.Position, KnowledgeSource.SamplesFound, null, found));
    }

    private OrderRejection MoveLaboratory(BuildingState building, MatchOrder order)
    {
        if (Definitions.GetBuilding(building.Definition).Expedition == null)
        {
            return OrderRejection.NotALaboratory;
        }

        if (!order.Placement.Rotation.IsDefined())
        {
            return OrderRejection.InvalidOrder;
        }

        if (!HasWholeCrew(building))
        {
            return OrderRejection.NeedsWholeCrew;
        }

        PlacementCheck check = CheckPlacement(building.Side, building.Definition, order.Placement, PlacementPurpose.Carry);
        if (!check.IsValid)
        {
            return OrderRejections.From(check.Rejection);
        }

        building.Learning.Pack(order.Placement);
        return OrderRejection.None;
    }

    private bool HasWholeCrew(BuildingState building) => _places.CrewOf(building.Id) >= 2;

    /// <summary>Packing goes on while both are at it, and is over when one of them leaves.</summary>
    private void TickPacking(BuildingState building, ExpeditionRecord expedition)
    {
        LearningState state = building.Learning;
        if (!HasWholeCrew(building))
        {
            state.StopPacking();
            return;
        }

        state.Surveyed += 1f;
        if (state.Surveyed < expedition.PackSeconds)
        {
            return;
        }

        UnitState[] crew = [.. UnitsInsideOf(building.Id).Where(unit => unit.IsOfCrew).OrderBy(unit => unit.Gathering == null).ThenBy(unit => unit.Id)];
        BuildPlacement to = state.PackedFor;
        DefinitionId good = Mode.Research!.Samples!.Good;
        Evacuate(building);
        if (crew[0].Gathering is GatheringState { HasCargo: false } hands && _stores!.TakeSupply(building.Id, good, int.MaxValue) is > 0 and int taken)
        {
            (hands.CargoType, hands.CargoAmount) = (good, taken);
        }

        int hp = building.Hp;
        Remove(building);
        _laboratoriesOnTheWay.Add(new LaboratoryOnTheWay(crew[0].Id, crew[1].Id, building.Side, building.Definition, to, hp, crew[0].Position, IsDown: false));
    }

    /// <summary>The laboratory that <paramref name="unit"/> carries with another; null without one.</summary>
    internal LaboratoryOnTheWay? LaboratoryOf(EntityId unit)
    {
        foreach (LaboratoryOnTheWay carried in _laboratoriesOnTheWay)
        {
            if (!carried.IsDown && carried.IsCarriedBy(unit))
            {
                return carried;
            }
        }

        return null;
    }

    private bool IsCarryingLaboratory(UnitState unit) => _laboratoriesOnTheWay.Count > 0 && LaboratoryOf(unit.Id) != null;

    /// <summary>True for the second of the two, who goes where the first goes.</summary>
    private bool IsSecondCarrier(UnitState unit) => _laboratoriesOnTheWay.Count > 0 && LaboratoryOf(unit.Id)?.Second == unit.Id;

    /// <summary><paramref name="unit"/> has another Order: what it carried with somebody is set up where they are, once everybody has had its turn.</summary>
    private void DropLaboratory(UnitState unit)
    {
        int index = _laboratoriesOnTheWay.FindIndex(carried => !carried.IsDown && carried.IsCarriedBy(unit.Id));
        if (index < 0)
        {
            return;
        }

        LaboratoryOnTheWay dropped = _laboratoriesOnTheWay[index];
        _laboratoriesOnTheWay[index] = dropped with { IsDown = true };
        foreach (EntityId carrier in new[] { dropped.First, dropped.Second })
        {
            if (_unitsById.TryGetValue(carrier, out UnitState? each))
            {
                each.Mover.Stop(this);
                PutOnGround(each);
            }
        }
    }

    /// <summary>After everybody moved: the second is behind the first, and what has arrived or was let go of is set up.</summary>
    private void TickLaboratoriesOnTheWay()
    {
        for (int i = 0; i < _laboratoriesOnTheWay.Count; i++)
        {
            LaboratoryOnTheWay carried = _laboratoriesOnTheWay[i];
            _unitsById.TryGetValue(carried.First, out UnitState? first);
            _unitsById.TryGetValue(carried.Second, out UnitState? second);
            bool isHeld = !carried.IsDown && first is { IsAlive: true, CanWork: true } && second is { IsAlive: true, CanWork: true };
            if (isHeld && !HasArrived(first!, carried))
            {
                Vector3 back = new(-(float)SimMath.Sin(first!.Yaw), 0f, -(float)SimMath.Cos(first.Yaw));
                Vector3 behind = first.Position + (back * SecondCarrierBehind);
                second!.Position = behind with { Y = GroundHeightAt(behind) };
                second.Yaw = first.Yaw;
                _laboratoriesOnTheWay[i] = carried with { At = first.Position };
                if (TryKeepCarrying(first, carried))
                {
                    continue;
                }
            }

            _laboratoriesOnTheWay.RemoveAt(i--);
            foreach (UnitState? each in new[] { first, second })
            {
                if (each != null && isHeld)
                {
                    each.Mover.Stop(this);
                    PutOnGround(each);
                }
            }

            SetUpLaboratory(carried, isHeld ? [first!, second!] : []);
        }
    }

    private bool TryKeepCarrying(UnitState first, LaboratoryOnTheWay carried)
    {
        if (first.Mover.IsMoving || first.RepathCooldown > 0f)
        {
            return true;
        }

        first.RepathCooldown = Definitions.Rules.WorkerRepathSeconds;
        return first.Mover.TryMoveTo(this, CenterOf(carried), StopBefore(carried), HalfDiagonalOf(carried));
    }

    private bool HasArrived(UnitState first, LaboratoryOnTheWay carried) => UnitMover.FlatDistance(first.Position, CenterOf(carried)) <= StopBefore(carried) + 0.5f;

    private Vector3 CenterOf(LaboratoryOnTheWay carried) => GroundCenterOf(Definitions.GetBuilding(carried.Laboratory), carried.To);

    private float StopBefore(LaboratoryOnTheWay carried) => HalfDiagonalOf(carried) + 0.5f;

    private float HalfDiagonalOf(LaboratoryOnTheWay carried) => BuildGrid.FootprintOf(Definitions.GetBuilding(carried.Laboratory), carried.To.Rotation).Length() * 0.5f;

    /// <summary>
    /// Sets a laboratory up where it was to go, or else as near as there is room to where it is. <paramref name="carriers"/> go in, and what the first of them has in hand is put down there. Where there is no
    /// room at all it is lost.
    /// </summary>
    private void SetUpLaboratory(LaboratoryOnTheWay carried, UnitState[] carriers)
    {
        BuildingRecord record = Definitions.GetBuilding(carried.Laboratory);
        if (IsDefeated(carried.Side) || PlaceFor(carried, record, isThere: carriers.Length > 0 && HasArrived(carriers[0], carried)) is not BuildPlacement place)
        {
            return;
        }

        BuildingState building = CreateBuilding(carried.Side, record, place, underConstruction: false);
        Pathfinder.ApplyChanges();
        SendUnitsOffSite();
        if (building.Hp > carried.Hp)
        {
            building.TakeDamage(building.Hp - SimMath.Max(1, carried.Hp), 0f);
        }

        foreach (UnitState unit in carriers)
        {
            if (unit.Gathering is GatheringState { HasCargo: true, CargoType: DefinitionId good } hands && good == Mode.Research!.Samples!.Good)
            {
                _stores!.PutAway(building.Side, new GoodsContext(building.Id, building.Position) { Reach = GoodsReach.Building }, good, hands.CargoAmount);
                (hands.CargoType, hands.CargoAmount) = (null, 0);
            }

            StartCrew(unit, building.Id);
        }
    }

    private BuildPlacement? PlaceFor(LaboratoryOnTheWay carried, BuildingRecord record, bool isThere)
    {
        if (isThere && IsFreeFor(carried, record, carried.To))
        {
            return carried.To;
        }

        BuildPlacement near = BuildGrid.Near(record, carried.At, carried.To.Rotation);
        for (int ring = 0; ring <= SetUpCells; ring++)
        {
            for (int z = -ring; z <= ring; z++)
            {
                for (int x = -ring; x <= ring; x += SimMath.Abs(z) == ring ? 1 : SimMath.Max(1, 2 * ring))
                {
                    BuildPlacement place = near with { GridX = near.GridX + x, GridZ = near.GridZ + z };
                    if (IsFreeFor(carried, record, place))
                    {
                        return place;
                    }
                }
            }
        }

        return null;
    }

    private bool IsFreeFor(LaboratoryOnTheWay carried, BuildingRecord record, BuildPlacement place) =>
        CheckPlacement(carried.Side, record.Id, place, PlacementPurpose.Carry) is { IsValid: true } check
        && CheckPhysicalRoom(record, place, check.Position) == PlacementRejection.None
        && TryClearPlace(carried.Side, record, place);
}
