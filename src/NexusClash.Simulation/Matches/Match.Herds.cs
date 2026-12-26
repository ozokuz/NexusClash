using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using NexusClash.Simulation.Buildings;
using NexusClash.Simulation.Carts;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Events;
using NexusClash.Simulation.Events.Effects;
using NexusClash.Simulation.Glades;
using NexusClash.Simulation.Goods;
using NexusClash.Simulation.Movement;
using NexusClash.Simulation.Units;

namespace NexusClash.Simulation.Matches;

/// <summary>Herds that somebody leads home out of a Glade, and beasts that pull Carts in place of a Worker.</summary>
public sealed partial class Match
{
    /// <summary>The animals under way, in the order they set off.</summary>
    private readonly List<LedAnimal> _herd = [];

    /// <summary>The Carts with a beast, in the order they got one.</summary>
    private readonly List<CartBeast> _cartBeasts = [];

    internal IReadOnlyList<LedAnimal> Herd => _herd;

    /// <summary>True for a Cart that a beast pulls.</summary>
    internal bool HasBeast(EntityId cart) => _cartBeasts.Count > 0 && _cartBeasts.Exists(beast => beast.Cart == cart);

    /// <summary>The Side whose people make way for <paramref name="unit"/>: for an animal of a herd the one it follows. A rival that stands in a lane bars it.</summary>
    internal SideId WalksFor(UnitState unit)
    {
        if (unit.Side == SideId.Neutral)
        {
            foreach (LedAnimal animal in _herd)
            {
                if (animal.Unit == unit.Id)
                {
                    return animal.Side;
                }
            }
        }

        return unit.Side;
    }

    /// <summary>How much <paramref name="cart"/> carries at once.</summary>
    internal int LoadOf(CartFleet fleet, CartState cart)
    {
        int index = _cartBeasts.Count == 0 ? -1 : _cartBeasts.FindIndex(beast => beast.Cart == cart.Id);
        return index < 0 ? fleet.Rules.Capacity : (int)((long)fleet.Rules.Capacity * _cartBeasts[index].LoadPerMille / 1000);
    }

    /// <summary>The most that one Cart of <paramref name="line"/> fetches at once.</summary>
    private int MostLoadOn(CartFleet fleet, CartLine line)
    {
        int most = fleet.Rules.Capacity;
        foreach (CartBeast beast in _cartBeasts)
        {
            most = fleet.Find(beast.Cart) is CartState cart && cart.Line == line.Id ? SimMath.Max(most, LoadOf(fleet, cart)) : most;
        }

        return most;
    }

    void IEventHost.LeadHome(ContestResult result, LeadHome lead)
    {
        if (result.Glade is not GladeState glade || !result.Winners.Any())
        {
            return;
        }

        SideId side = result.Winners.First();
        DefinitionId choice = glade.Answers[^1].Choice;
        bool isTakenOver = false;
        for (int i = 0; i < _herd.Count; i++)
        {
            if (_herd[i].Glade == glade.Id)
            {
                _herd[i] = _herd[i] with { Side = side, Choice = choice, PerMille = result.PerMille };
                isTakenOver = true;
            }
        }

        if (isTakenOver)
        {
            return;
        }

        ((IEventHost)this).ClearMiddle(result);
        for (int i = 0; i < lead.Count; i++)
        {
            // Two abreast, in the middle.
            Vector3 place = glade.Position + new Vector3((i % 2 * 1.8f) - 0.9f, 0f, (i / 2 * 1.8f) - 0.9f);
            TrySampleNavMesh(place, WalkerSampleDistance, out Vector3 ground);
            _herd.Add(new LedAnimal(SpawnNeutral(lead.Unit, ground, NeutralGoal.Stand()), glade.Id, choice, side, result.PerMille, _tick + TicksOf(i * lead.SecondsApart)));
        }
    }

    private void TickHerd()
    {
        for (int i = 0; i < _herd.Count;)
        {
            LedAnimal animal = _herd[i];
            if (!_unitsById.TryGetValue(animal.Unit, out UnitState? unit) || !unit.IsAlive)
            {
                _herd.RemoveAt(i);
                continue;
            }

            if (_tick < animal.SetsOffAt)
            {
                i++;
                continue;
            }

            // Without an HQ it waits where it is.
            Vector3 home = ((IEventHost)this).HomeOf(animal.Side) ?? unit.Position;
            LeadHome lead = ContentOf(FindGlade(animal.Glade)!).Find(animal.Choice)!.Effects.OfType<LeadHome>().First();
            if (home != unit.Position && UnitMover.FlatDistance(unit.Position, home) <= lead.HomeReach)
            {
                _herd.RemoveAt(i);
                BringHome(animal, lead, home);
                continue;
            }

            if (UnitMover.FlatDistance(unit.Neutral!.Post, home) > 0.01f)
            {
                unit.Neutral.Follow(NeutralGoal.Stand(home), unit.Position);
            }

            i++;
        }
    }

    private void BringHome(LedAnimal animal, LeadHome lead, Vector3 home)
    {
        ((IEventHost)this).SendAway(animal.Unit);
        ContestResult result = new([new ContestStanding(animal.Side, 1, 1)]) { PerMille = animal.PerMille };
        foreach (EventEffect effect in lead.AtHome)
        {
            effect.Apply(this, result);
            foreach (GoodAmount brought in effect.Goods)
            {
                _tickEvents.Add(new GladeGoodsBrought(_tick, animal.Side, home, brought.Good, brought.Amount * animal.PerMille / 1000));
            }
        }
    }

    void IEventHost.HarnessBeasts(SideId side, HarnessBeasts beasts)
    {
        if (_fleet is not CartFleet fleet || ((IEventHost)this).HomeOf(side) is not Vector3 home)
        {
            return;
        }

        BuildingState hq = _buildings.Where(building => building.Side == side && building.IsAlive).OrderBy(building => UnitMover.FlatDistance(building.Position, home)).ThenBy(building => building.Id.Value).First();
        for (int i = 0; i < beasts.Count; i++)
        {
            CartState cart = fleet.Carts.Where(each => each.Side == side && each.IsAlive && !HasBeast(each.Id)).OrderBy(each => UnitMover.FlatDistance(each.Position, home)).ThenBy(each => each.Id.Value).FirstOrDefault()
                ?? fleet.Find(AddCart(side, hq.Id))!;
            ReleasePuller(fleet, cart);
            _cartBeasts.Add(new CartBeast(cart.Id, beasts.LoadPerMille));
            cart.IsHarnessed = true;
            cart.IsBroken = false;
            cart.RepairLeft = 0f;
            cart.BreakIn = float.PositiveInfinity;
            cart.LookAgainAt = _tick;
        }
    }

    private void WalkHerds(IStateWalker walker)
    {
        WalkList<LedAnimal>(walker, _herd, animal => LedAnimal.Walk(walker, animal));
        WalkList<CartBeast>(walker, _cartBeasts, beast => CartBeast.Walk(walker, beast));
    }
}
