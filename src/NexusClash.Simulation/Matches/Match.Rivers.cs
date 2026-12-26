using System.Collections.Generic;
using System.Numerics;
using NexusClash.Simulation.Buildings;
using NexusClash.Simulation.Carts;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Goods;
using NexusClash.Simulation.Peoples;
using NexusClash.Simulation.Roads;
using NexusClash.Simulation.Units;

namespace NexusClash.Simulation.Matches;

/// <summary>
/// The dry river of a people (<see cref="RiverRecord"/>): a strip across the Map that everybody sees. Anybody may build there. In one Storm, which only those who know the river hear of before, it comes back, and takes
/// all that is in it until the Storm is over: buildings but no HQ, roads, Carts, and what lies there. Whoever stands in it is carried to the bank.
/// </summary>
public sealed partial class Match
{
    /// <summary>How fast the water carries somebody out, in metres a second.</summary>
    private const float WaterSpeed = 8f;

    /// <summary>How far beyond the bank it leaves them, in metres.</summary>
    private const float BeyondBank = 1.5f;

    /// <summary>The way of the river through <paramref name="middle"/>: of those that keep away from every HQ the one that is farthest from the nearest and goes up and down least. Null when there is none.</summary>
    private RiverBed? FindRiver(RiverRecord rules, Vector3 middle)
    {
        List<Vector3> homes = [];
        foreach (SideId side in _sides)
        {
            if (((Events.IEventHost)this).HomeOf(side) is Vector3 home)
            {
                homes.Add(home);
            }
        }

        Vector2 half = (Map?.Size ?? Settings.MapSize) * 0.5f;
        RiverBed? best = null;
        float least = float.MaxValue;
        for (int i = 0; i < WaysAcross; i++)
        {
            Vector3 heading = Direction(i * SimMath.Pi / WaysAcross);
            RiverBed river = new(ToEdge(middle, -heading, half), ToEdge(middle, heading, half), rules.Width);
            float nearest = float.MaxValue;
            foreach (Vector3 home in homes)
            {
                nearest = SimMath.Min(nearest, SimMath.Abs(river.AsideOf(home)));
            }

            if (homes.Count > 0 && nearest < rules.KeepsFrom + (rules.Width * 0.5f))
            {
                continue;
            }

            // The farther from the nearest HQ, the fairer: nobody has it at the door.
            float bad = ClimbOf(river) - (homes.Count == 0 ? 0f : nearest);
            if (bad < least)
            {
                (best, least) = (river, bad);
            }
        }

        return best;
    }

    /// <summary>How many metres the ground goes up and down along the middle of <paramref name="river"/>.</summary>
    private float ClimbOf(RiverBed river)
    {
        const int steps = 40;
        float climb = 0f;
        float before = GroundHeightAt(river.From);
        for (int i = 1; i <= steps; i++)
        {
            float height = GroundHeightAt(Vector3.Lerp(river.From, river.To, i / (float)steps));
            climb += SimMath.Abs(height - before);
            before = height;
        }

        return climb;
    }

    private static Vector3 ToEdge(Vector3 from, Vector3 heading, Vector2 half)
    {
        float x = SimMath.Abs(heading.X) < 1e-4f ? float.MaxValue : ((heading.X > 0f ? half.X : -half.X) - from.X) / heading.X;
        float z = SimMath.Abs(heading.Z) < 1e-4f ? float.MaxValue : ((heading.Z > 0f ? half.Y : -half.Y) - from.Z) / heading.Z;
        return (from + (heading * SimMath.Min(x, z))) with { Y = 0f };
    }

    int IPeopleHost.ThingsInRiverOf(PeopleState people, SideId side)
    {
        if (people.River is not RiverBed river)
        {
            return 0;
        }

        int things = 0;
        foreach (BuildingState building in _buildings)
        {
            things += building.Side == side && building.IsAlive && river.Touches(building.Position, building.Footprint) ? 1 : 0;
        }

        foreach ((int cell, SideId by) in people.RoadsLaid)
        {
            things += by == side && _roads!.At(cell).Kind != RoadKind.None ? 1 : 0;
        }

        return things;
    }

    /// <summary><paramref name="side"/> just laid a road on <paramref name="cell"/>: nobody can tell from the road whose work it is, so a people that minds remembers.</summary>
    private void NoteRoadLaid(SideId side, int cell)
    {
        foreach (PeopleState people in _peoples)
        {
            if (people.River?.Has(_roads!.CenterOf(cell)) == true)
            {
                people.RoadsLaid[cell] = side;
            }
        }
    }

    /// <summary>True while the river of <paramref name="people"/> is there.</summary>
    internal bool IsRiverBack(PeopleState people) => people.RiverCameIn > 0 && people.RiverCameIn == WeatherCycle && IsStormOn;

    /// <summary>A Storm breaks: the river whose time it is comes back with it.</summary>
    private void BringRiversBack()
    {
        foreach (PeopleState people in _peoples)
        {
            if (people.RiverCycle > 0 && people.RiverCycle <= WeatherCycle)
            {
                people.RiverCycle = 0;
                people.RiverCameIn = WeatherCycle;
                _tickEvents.Add(new PeopleTurned(_tick, SideId.Neutral, PlaceOf(people), people.Event, PeopleNews.RiverBack));
                WashOut(people, people.Record.River!.Harm);
            }
        }
    }

    private void TickRivers()
    {
        if (_peoples.Count == 0 || !IsStormOn || _tick % TickRate.TicksPerSecond != 0)
        {
            return;
        }

        foreach (PeopleState people in _peoples)
        {
            if (IsRiverBack(people))
            {
                WashOut(people, 0);
            }
        }
    }

    /// <summary>Takes what is in the river of <paramref name="people"/>, and carries people out of it, who lose <paramref name="harm"/> thousandths of their HP.</summary>
    private void WashOut(PeopleState people, int harm)
    {
        RiverBed river = people.River!;
        foreach (BuildingState building in _buildings.FindAll(each => IsInItsWay(each) && river.Touches(each.Position, each.Footprint)))
        {
            DealDamage(building.Id, building.Hp, EntityId.None);
        }

        if (_roads is RoadNetwork roads)
        {
            foreach (CartState cart in new List<CartState>(_fleet?.Carts ?? []))
            {
                if (cart.At.IsNone && river.Has(cart.Position))
                {
                    SwallowCart(_fleet!, cart);
                }
            }

            TearUp(roads, CellsWithRoadIn(roads, river));
            people.RoadsLaid.Clear();
        }

        foreach (GroundPile pile in _piles)
        {
            if (river.Has(pile.Position))
            {
                // It is gone with this tick, and counted as any other whose time is up.
                pile.Tick(pile.SecondsLeft);
            }
        }

        foreach (UnitState unit in new List<UnitState>(_units))
        {
            if (!unit.IsAlive || unit.Side == SideId.Neutral || unit.Forced.IsFlight || !river.Has(unit.Position))
            {
                continue;
            }

            if (SimMath.Min(unit.MaxHp * harm / 1000, unit.Hp - 1) is > 0 and int hurt)
            {
                DealDamage(unit.Id, hurt, EntityId.None);
            }

            // To the nearer bank, straight across.
            float aside = river.AsideOf(unit.Position);
            Vector3 along = SimMath.Normalize(river.To - river.From);
            Vector3 across = new Vector3(along.Z, 0f, -along.X) * (aside >= 0f ? 1f : -1f);
            ClearOrders(unit);
            PushAway(unit, unit.Position - across, (river.Width * 0.5f) - SimMath.Abs(aside) + BeyondBank, WaterSpeed);
        }
    }

    private static List<int> CellsWithRoadIn(RoadNetwork roads, RiverBed river)
    {
        List<int> cells = [];
        System.ReadOnlySpan<byte> codes = roads.Codes;
        for (int cell = 0; cell < codes.Length; cell++)
        {
            if (codes[cell] != 0 && river.Has(roads.CenterOf(cell)))
            {
                cells.Add(cell);
            }
        }

        return cells;
    }

    /// <summary><paramref name="cart"/> and what is on it are gone, not spilled.</summary>
    private void SwallowCart(CartFleet fleet, CartState cart, GoodsFlow flow = GoodsFlow.WashedAway)
    {
        if (cart.Load is GoodAmount load)
        {
            NoteLostOnTheWay(cart, load.Amount, null);
            _stores!.Note(flow, [load]);
            cart.SetLoad(load.Good, 0);
        }

        LoseCart(fleet, cart);
    }
}
