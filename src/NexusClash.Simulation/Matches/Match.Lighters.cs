using System.Collections.Generic;
using NexusClash.Simulation.Buildings;
using NexusClash.Simulation.Carts;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Goods;
using NexusClash.Simulation.Navigation;
using NexusClash.Simulation.Peoples;
using NexusClash.Simulation.Peoples.Gifts;
using NexusClash.Simulation.Units;

namespace NexusClash.Simulation.Matches;

/// <summary>
/// The people who haul for the Side with their flag (<see cref="HaulAcross"/>): they serve its lines from one bank of their dry river to the other, beside its Carts or without any, and need no road. What is on them is
/// reserved in the stores as any hauler's load is.
/// </summary>
public sealed partial class Match
{
    /// <summary>True for a boat of a people with Goods aboard.</summary>
    internal bool IsLadenLighter(EntityId unit)
    {
        foreach (PeopleState people in _peoples)
        {
            foreach (Lighter lighter in people.Lighters)
            {
                if (lighter.Unit == unit)
                {
                    return lighter.Load != null;
                }
            }
        }

        return false;
    }

    /// <summary>How long one that found nothing to do waits before it looks again.</summary>
    private const int LighterLookTicks = TickRate.TicksPerSecond;

    /// <summary>How long what falls off one lies there, in seconds.</summary>
    private const float LighterPileSeconds = 120f;

    private void TickPeoples()
    {
        if (_peoples.Count == 0)
        {
            return;
        }

        TickRivers();
        Foresee();
        TickCourts();
        TickTruces();
        TickShows();
        foreach (PeopleState people in _peoples)
        {
            for (int i = 0; i < people.Lighters.Count; i++)
            {
                if (people.Flag is SideId side && _unitsById.TryGetValue(people.Lighters[i].Unit, out UnitState? unit) && unit.IsAlive)
                {
                    people.Lighters[i] = TickLighter(people, side, people.Lighters[i], unit);
                }
            }
        }
    }

    /// <summary>The flag of <paramref name="people"/> went up or down, or a new cycle begins: whoever hauls for the old Side stops, and as many as should haul for the new one come.</summary>
    private void ServeFlag(PeopleState people, bool isNewSide = true)
    {
        if (isNewSide)
        {
            foreach (Lighter lighter in people.Lighters.ToArray())
            {
                if (_unitsById.TryGetValue(lighter.Unit, out UnitState? unit))
                {
                    DropLighter(unit);
                    ((Events.IEventHost)this).SendAway(unit.Id);
                }
            }

            people.Lighters.Clear();
        }

        if (_stores == null || people.Flag == null || people.Gift<HaulAcross>() is not HaulAcross haul)
        {
            return;
        }

        for (int i = people.Lighters.Count; i < haul.Count; i++)
        {
            if (TrySampleNavMesh(PlaceOf(people), WalkerSampleDistance + _eventGrounds[people.Ground].Size.X, out System.Numerics.Vector3 place))
            {
                people.Lighters.Add(new Lighter(SpawnNeutral(haul.Lighter, place, NeutralGoal.Stand()), null, EntityId.None));
            }
        }
    }

    private Lighter TickLighter(PeopleState people, SideId side, Lighter lighter, UnitState unit)
    {
        LocalStores stores = _stores!;
        if (stores.HaulOf(unit.Id) is not Haul haul)
        {
            if (_tick % LighterLookTicks != 0)
            {
                return lighter;
            }

            if (lighter.Load is GoodAmount left)
            {
                return FindPlaceFor(side, lighter, unit, left);
            }

            return TakeJob(people, side, lighter, unit);
        }

        EntityId goal = haul.IsPickedUp ? haul.To : haul.From;
        if (!_buildingsById.TryGetValue(goal, out BuildingState? building) || !building.IsOperational || building.Side != side)
        {
            stores.Cancel(unit.Id);
            return lighter;
        }

        if (!IsAtGround(unit, building.NavFootprint))
        {
            return lighter;
        }

        if (!haul.IsPickedUp)
        {
            stores.PickUp(unit.Id);
            SendLighter(unit, haul.To);
            return lighter with { Load = new GoodAmount(haul.Good, haul.Amount) };
        }

        stores.PutDown(unit.Id);
        _fleet?.LineOf(lighter.Line)?.NoteDelivered(haul.To, haul.Good, haul.Amount);
        return TakeJob(people, side, lighter with { Load = null, Line = EntityId.None }, unit);
    }

    /// <summary>The line across the river with most to haul now, there or back; it goes home when there is none.</summary>
    private Lighter TakeJob(PeopleState people, SideId side, Lighter lighter, UnitState unit)
    {
        if (_fleet is not CartFleet fleet || people.River is not RiverBed river || people.Gift<HaulAcross>() is not HaulAcross gift)
        {
            return lighter;
        }

        LocalStores stores = _stores!;
        (CartLine? line, DefinitionId good, EntityId from, EntityId to, int amount) best = default;
        foreach (CartLine line in fleet.Lines)
        {
            if (line.Side != side || !_buildingsById.TryGetValue(line.From, out BuildingState? one) || !_buildingsById.TryGetValue(line.To, out BuildingState? other) || !river.IsBetween(one.Position, other.Position))
            {
                continue;
            }

            foreach ((DefinitionId? ware, EntityId from, EntityId to) in new[] { ((DefinitionId?)line.Good, line.From, line.To), (line.ReturnGood, line.To, line.From) })
            {
                if (ware is not DefinitionId good || !IsOpenForGoods(from) || !IsOpenForGoods(to) || stores.At(from) is not BuildingStores here)
                {
                    continue;
                }

                int spare = stores.FetchableAt(from, good) - here.KeepOf(stores.IndexOf(good));
                int amount = SimMath.Min(gift.Load, SimMath.Min(spare, RoomToBring(to, good)));
                if (amount > best.amount)
                {
                    best = (line, good, from, to, amount);
                }
            }
        }

        if (best.line == null || stores.Reserve(unit.Id, best.good, best.from, best.to, best.amount) == 0)
        {
            SendLighter(unit, people.Building);
            return lighter with { Line = EntityId.None };
        }

        SendLighter(unit, best.from);
        return lighter with { Line = best.line.Id };
    }

    /// <summary>Where it was going is gone: it brings its load to the nearest HQ or Depot of <paramref name="side"/> with room, or puts it down where it stands.</summary>
    private Lighter FindPlaceFor(SideId side, Lighter lighter, UnitState unit, GoodAmount load)
    {
        LocalStores stores = _stores!;
        EntityId nearest = EntityId.None;
        float least = float.MaxValue;
        foreach (BuildingStores at in stores.Buildings)
        {
            if (at.Depot != null && _buildingsById.TryGetValue(at.Building, out BuildingState? building) && building.Side == side && building.IsOperational && stores.RoomAt(at.Building, load.Good) >= load.Amount
                && DistanceToEdge(building, unit.Position) < least)
            {
                nearest = at.Building;
                least = DistanceToEdge(building, unit.Position);
            }
        }

        if (nearest.IsNone || stores.Reserve(unit.Id, load.Good, EntityId.None, nearest, load.Amount) == 0)
        {
            DropPile(load.Good, unit.Position, load.Amount, LighterPileSeconds);
            NoteMovedToGround(load);
            return lighter with { Load = null, Line = EntityId.None };
        }

        SendLighter(unit, nearest);
        return lighter;
    }

    private void SendLighter(UnitState unit, EntityId to)
    {
        if (_buildingsById.TryGetValue(to, out BuildingState? building))
        {
            NavFootprint ground = building.NavFootprint;
            unit.Neutral!.Follow(NeutralGoal.Stand(TryFindInteractionPoint(unit, ground.Center, ground.Size, InteractionReachOf(unit), out System.Numerics.Vector3 point, out _) ? point : building.Position), unit.Position);
        }
    }

    /// <summary>What is on <paramref name="unit"/> falls down, if it is one of those who haul.</summary>
    private void DropLighter(UnitState unit)
    {
        foreach (PeopleState people in _peoples)
        {
            int index = people.Lighters.FindIndex(lighter => lighter.Unit == unit.Id);
            if (index < 0)
            {
                continue;
            }

            _stores!.Cancel(unit.Id);
            if (people.Lighters[index].Load is GoodAmount load)
            {
                DropPile(load.Good, unit.Position, load.Amount, LighterPileSeconds);
                NoteMovedToGround(load);
            }

            people.Lighters.RemoveAt(index);
            return;
        }
    }

    /// <summary>What <see cref="DropPile"/> counts as new was there before.</summary>
    private void NoteMovedToGround(GoodAmount load) => _stores!.Note(GoodsFlow.Used, [load]);
}
