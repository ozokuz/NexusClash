using System.Collections.Generic;
using NexusClash.Simulation.Buildings;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Goods;
using NexusClash.Simulation.Orders;
using NexusClash.Simulation.People;
using NexusClash.Simulation.Units;

namespace NexusClash.Simulation.Matches;

/// <summary>
/// The Commons: a shelf with a row for each comfort its Side puts there. Haulers fill it like any In-tray, robbers empty it like one, and those who live near use it up. One of a
/// Good lasts so many people for a cycle (<see cref="ComfortRecord.PeoplePerGood"/>), so the more live near, the faster it goes. A comfort counts for the Side while it
/// reaches enough of all its people.
/// </summary>
public sealed partial class Match
{
    /// <summary>The shelf of <paramref name="building"/>; null for anything but a finished Commons, and in a mode without people.</summary>
    internal CommonsState? CommonsOf(BuildingState building) =>
        _moods == null || building.IsUnderConstruction || Definitions.GetBuilding(building.Definition).ShelfRows <= 0 ? null : building.Commons;

    /// <summary>What the In-tray of <paramref name="building"/> takes for its shelf: the bigger its trays, the longer it lasts and the more there is to rob.</summary>
    private IEnumerable<GoodAmount> ShelfNeedsOf(BuildingState building, int batches)
    {
        if (CommonsOf(building) is CommonsState commons && FactionOf(building.Side).Mood is MoodRecord rules)
        {
            foreach (ShelfRow row in commons.Rows)
            {
                yield return new GoodAmount(rules.Comforts[row.Comfort].Good, Definitions.GetBuilding(building.Definition).ShelfBatch * batches);
            }
        }
    }

    /// <summary>For how many of those who live near each open Commons of <paramref name="side"/> it cares now, and how many people it has in all. Nobody has comforts on a long shift or while they rest after one.</summary>
    internal (List<(BuildingState Commons, int People)> Near, int All) PeopleNearCommons(SideId side)
    {
        List<BuildingState> open = _buildings.FindAll(building => building.Side == side && building.IsOperational && CommonsOf(building) != null);
        int all = 0;
        int rested = 0;
        foreach (List<UnitState> units in new[] { _units, _unitsInside })
        {
            foreach (UnitState unit in units)
            {
                if (unit.Side == side && unit.IsAlive && unit.Hero == null)
                {
                    all++;
                    rested += unit.TicksToRest > 0 || IsOverworked(unit) ? 0 : 1;
                }
            }
        }

        if (open.Count == 0)
        {
            return ([], all);
        }

        int[] beds = new int[open.Count];
        int allBeds = 0;
        float reach = FactionOf(side).Mood!.CommonsReach;
        foreach (BuildingState home in _buildings)
        {
            if (home.Side != side || !home.IsAlive || home.IsUnderConstruction || HousingOf(home) is not (> 0 and int housing))
            {
                continue;
            }

            allBeds += housing;
            (int nearest, float closest) = (-1, reach);
            for (int i = 0; i < open.Count; i++)
            {
                float distance = DistanceToEdge(open[i], home.Position);
                (nearest, closest) = distance <= closest ? (i, distance) : (nearest, closest);
            }

            if (nearest >= 0)
            {
                beds[nearest] += housing;
            }
        }

        // Where nobody has a bed, everybody comes to the first one.
        (beds[0], allBeds) = allBeds == 0 ? (1, 1) : (beds[0], allBeds);
        List<(BuildingState, int)> near = [];
        for (int i = 0; i < open.Count; i++)
        {
            near.Add((open[i], (int)((((long)rested * beds[i]) + allBeds - 1) / allBeds)));
        }

        return (near, all);
    }

    /// <summary>For how many people <paramref name="commons"/> cares, as views show it: worked out with the rest of the mood, once a second and not for every view.</summary>
    internal int ShownPeopleNear(BuildingState commons) =>
        MoodOf(commons.Side) is SideMood mood ? (mood.Near ??= ByIdOf(PeopleNearCommons(commons.Side).Near)).Find(near => near.Commons == commons.Id).People : 0;

    private static List<(EntityId Commons, int People)> ByIdOf(List<(BuildingState Commons, int People)> near) => near.ConvertAll(one => (one.Commons.Id, one.People));

    /// <summary>One second of what people use from the shelves, and which comforts reach enough of them.</summary>
    private void UseComforts(SideId side, SideMood mood)
    {
        MoodRecord rules = FactionOf(side).Mood!;
        if (rules.Comforts.Count == 0)
        {
            return;
        }

        int[] reached = new int[rules.Comforts.Count];
        (List<(BuildingState Commons, int People)> near, int all) = PeopleNearCommons(side);
        mood.Near = ByIdOf(near);
        foreach ((BuildingState building, int people) in near)
        {
            foreach (ShelfRow row in building.Commons.Rows)
            {
                ComfortRecord comfort = rules.Comforts[row.Comfort];
                row.TicksLeft = SimMath.Max(0, row.TicksLeft - TickRate.TicksPerSecond);
                if (row.TicksLeft == 0 && people > 0 && _stores!.TryUse(building.Id, comfort.Good, GoodsFlow.Enjoyed))
                {
                    row.TicksLeft = SimMath.Max(TickRate.TicksPerSecond, (int)((long)CycleTicks * comfort.PeoplePerGood / people));
                    row.WasServed = true;
                }

                reached[row.Comfort] += row.TicksLeft > 0 ? people : 0;
            }
        }

        for (int i = 0; i < reached.Length; i++)
        {
            ComfortState comfort = mood.Comforts[i];
            comfort.IsHad = reached[i] > 0 && reached[i] * 100 >= all * rules.ReachedPercent;
            comfort.Samples += comfort.IsHad ? 1 : 0;
            mood.IsDull &= !(comfort.IsHad && rules.Comforts[i].IsLuxury);
        }
    }

    /// <summary>True when a row of comfort number <paramref name="comfort"/> on a shelf of <paramref name="side"/> had something and has nothing now.</summary>
    private bool HasEmptyRow(SideId side, int comfort)
    {
        foreach (BuildingState building in _buildings)
        {
            // With nobody near, what lies there is only not used.
            if (building.Side == side && building.IsAlive && CommonsOf(building)?.RowOf(comfort) is { WasServed: true, TicksLeft: 0 }
                && _stores!.At(building.Id)?.InTray?.Held(_stores.IndexOf(FactionOf(side).Mood!.Comforts[comfort].Good)) is null or 0)
            {
                return true;
            }
        }

        return false;
    }

    private OrderRejection SetShelf(SideId issuer, MatchOrder order)
    {
        OrderRejection rejection = CheckCommons(issuer, order, out BuildingState? building);
        if (rejection != OrderRejection.None)
        {
            return rejection;
        }

        if (order.Definition is not DefinitionId good || FactionOf(issuer).Mood?.ComfortOf(good) is not (>= 0 and int comfort))
        {
            return OrderRejection.NotAComfort;
        }

        CommonsState commons = CommonsOf(building!)!;
        ShelfRow? row = commons.RowOf(comfort);
        if (row != null == (order.Value == 1))
        {
            return OrderRejection.AlreadySet;
        }

        if (row != null)
        {
            commons.Rows.Remove(row);
        }
        else if (commons.Rows.Count >= Definitions.GetBuilding(building!.Definition).ShelfRows)
        {
            return OrderRejection.ShelfIsFull;
        }
        else
        {
            commons.Rows.Add(new ShelfRow { Comfort = comfort });
        }

        SizeTrays(building!);
        return OrderRejection.None;
    }

    private OrderRejection LockCommons(SideId issuer, MatchOrder order)
    {
        OrderRejection rejection = CheckCommons(issuer, order, out BuildingState? building);
        if (rejection == OrderRejection.None)
        {
            CommonsState commons = CommonsOf(building!)!;
            rejection = commons.IsLocked == (order.Value == 1) ? OrderRejection.AlreadySet : OrderRejection.None;
            commons.IsLocked = order.Value == 1;
        }

        return rejection;
    }

    private OrderRejection CheckCommons(SideId issuer, MatchOrder order, out BuildingState? building)
    {
        OrderRejection rejection = ValidateOwnBuilding(issuer, order.Target, out building);
        return rejection != OrderRejection.None ? rejection
            : order.Value is not (0 or 1) ? OrderRejection.InvalidOrder
            : CommonsOf(building!) == null ? OrderRejection.HasNoShelf
            : OrderRejection.None;
    }
}
