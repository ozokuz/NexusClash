using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using NexusClash.Simulation.Buildings;
using NexusClash.Simulation.Carts;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Goods;
using NexusClash.Simulation.Movement;
using NexusClash.Simulation.Units;
using NexusClash.Simulation.Weather;

namespace NexusClash.Simulation.Matches;

/// <summary>
/// A Worker with empty hands who walks somewhere takes a load along that lies on its way and is wanted on its way (<see cref="CarryAlong"/>). It
/// keeps its Order: this only comes between it and its walk, which it takes up again once the load is down. What it carries is a
/// <see cref="Haul"/> like any other, while its gathering is in none of the phases of those that haul.
/// </summary>
public sealed partial class Match
{
    /// <summary>How often a Worker on its way looks for something to take along.</summary>
    private const int AlongLookTicks = 30;

    /// <summary>What <see cref="CollectStoresAlong"/> last found, with how far each is from the Worker and from its goal.</summary>
    private readonly List<(BuildingStores Stores, float FromUnit, float ToGoal)> _storesAlong = [];

    /// <summary>True for a Unit that carries something along on its way, or goes to fetch it.</summary>
    internal bool CarriesAlong(UnitState unit) => IsFreeForLoad(unit) && _stores?.HaulOf(unit.Id) != null;

    /// <summary>What a robber has on its way home is a <see cref="Haul"/> too, but nothing in its hands.</summary>
    private static bool IsFreeForLoad(UnitState unit) => unit.Stealing is not { IsUnderWay: true } && unit.Gathering is { Phase: GatheringPhase.Idle or GatheringPhase.MovingToDeposit, Pile.IsNone: true };

    /// <summary>One tick of that; false when <paramref name="unit"/> has nothing along and goes on with its Order.</summary>
    private bool TickAlong(UnitState unit)
    {
        if (AlongRuleOf(unit.Side) is not CarryAlong rule || _stores is not LocalStores stores || !IsFreeForLoad(unit) || unit.Gathering is not GatheringState hands)
        {
            return false;
        }

        if (stores.HaulOf(unit.Id) is Haul haul)
        {
            CarryAlong(stores, unit, hands, haul);
            return true;
        }

        if ((_tick + unit.Id.Value) % AlongLookTicks != 0 || hands.HasCargo || !unit.Mover.IsMoving || unit.Hurt != null || IsHauler(unit.Id)
            || GoalOfWalk(unit) is not Vector3 goal
            || FindLoadAlong(stores, unit, goal, rule) is not Haul load)
        {
            return false;
        }

        stores.Reserve(unit.Id, load.Good, load.From, load.To, load.Amount);
        unit.Mover.Stop(this);
        unit.RepathCooldown = 0f;
        hands.UnloadTimer = 0f;
        return true;
    }

    /// <summary>How the Workers of <paramref name="side"/> take loads along; null while they don't. Each of them asks in every tick, so what only cards could give is asked for only while one is in play.</summary>
    private CarryAlong? AlongRuleOf(SideId side) => ResearchOf(side)?.Along ?? (_cards.Count == 0 ? null : EffectsFor<CarryAlong>(side).FirstOrDefault());

    /// <summary>Where <paramref name="unit"/> walks by an Order after which it would go on by itself: to a crew, a building site, a Deposit, a meal, or a shelter while there is still time. Null for any other walk.</summary>
    private Vector3? GoalOfWalk(UnitState unit)
    {
        EntityId building = unit.NeedTrip is { IsServed: false } trip ? trip.At
            : unit.NeedTrip != null ? EntityId.None
            : !unit.Crewing.IsNone ? unit.Crewing
            : unit.Refuge is RefugeState refuge ? (PhaseFor(unit.Side) == WeatherPhase.Storm ? EntityId.None : refuge.Building)
            : unit.Builder is { Phase: BuilderPhase.MovingToConstructionSite } builder ? builder.ConstructionSite
            : EntityId.None;
        return _buildingsById.TryGetValue(building, out BuildingState? state) ? state.Position
            : building.IsNone && unit is { NeedTrip: null, Refuge: null, Gathering.Phase: GatheringPhase.MovingToDeposit } && TryGetDeposit(unit.Gathering.Deposit, out DepositState deposit) ? deposit.Position
            : null;
    }

    /// <summary>
    /// The load that takes <paramref name="unit"/> the least out of its way to <paramref name="goal"/>: out of a tray or a store into a
    /// building that needs it, or else out of a tray into a Depot. Null when none is near enough.
    /// </summary>
    private Haul? FindLoadAlong(LocalStores stores, UnitState unit, Vector3 goal, CarryAlong rule)
    {
        Haul? best = null;
        (bool IsToDepot, float Detour) least = (true, float.PositiveInfinity);
        float direct = UnitMover.FlatDistance(unit.Position, goal);
        CollectStoresAlong(stores, unit, goal, direct + rule.DetourMetres);
        foreach ((BuildingStores from, float toSource, float fromSource) in _storesAlong)
        {
            if (toSource + fromSource - direct > rule.DetourMetres || !IsOpenForGoods(from.Building) || !HasLightLoad(stores, from.Building))
            {
                continue;
            }

            foreach ((BuildingStores to, _, float toGoal) in _storesAlong)
            {
                float detour = toSource + UnitMover.FlatDistance(from.Position, to.Position) + toGoal - direct;
                bool isToStore = to.Table != null || to.Heap != null;
                if (to == from || detour > rule.DetourMetres || (isToStore, detour).CompareTo(least) >= 0
                    || (isToStore && from.OutTray == null) || !IsOpenForGoods(to.Building) || LacksRoad(unit.Side, from.Building, to.Building))
                {
                    continue;
                }

                foreach (GoodRecord good in Definitions.Goods)
                {
                    int amount = good.IsHeavy ? 0 : SimMath.Min(rule.Load, stores.FetchableAt(from.Building, good.Id));
                    amount = amount > 0 ? SimMath.Min(amount, RoomToBring(to.Building, good.Id)) : 0;
                    if (amount > 0)
                    {
                        (best, least) = (new Haul(unit.Id, good.Id, amount, from.Building, default, to.Building, default), (isToStore, detour));
                        break;
                    }
                }
            }
        }

        return best;
    }

    /// <summary>
    /// The stores of its own Side that a way of at most <paramref name="longest"/> metres from <paramref name="unit"/> to <paramref name="goal"/> can
    /// touch, in the order of the match. Looking for a load goes over all pairs, and of a large colony only few stores are near one way.
    /// </summary>
    private void CollectStoresAlong(LocalStores stores, UnitState unit, Vector3 goal, float longest)
    {
        // More than what rounding can take from the sum of three distances.
        const float margin = 0.1f;
        _storesAlong.Clear();
        foreach (BuildingStores each in stores.Buildings)
        {
            if (each.Side != unit.Side)
            {
                continue;
            }

            float fromUnit = UnitMover.FlatDistance(unit.Position, each.Position);
            float toGoal = UnitMover.FlatDistance(each.Position, goal);
            if (fromUnit + toGoal <= longest + margin)
            {
                _storesAlong.Add((each, fromUnit, toGoal));
            }
        }
    }

    private bool HasLightLoad(LocalStores stores, EntityId building)
    {
        foreach (GoodRecord good in Definitions.Goods)
        {
            if (!good.IsHeavy && stores.FetchableAt(building, good.Id) > 0)
            {
                return true;
            }
        }

        return false;
    }

    private void CarryAlong(LocalStores stores, UnitState unit, GatheringState hands, Haul haul)
    {
        EntityId end = haul.IsPickedUp ? haul.To : haul.From;
        bool isTooLate = unit.Refuge != null && PhaseFor(unit.Side) == WeatherPhase.Storm;
        if (isTooLate || !IsOpenForGoods(end) || (!IsAtBuilding(unit, _buildingsById[end]) && !TryKeepWalkingTo(unit, _buildingsById[end])))
        {
            LetLoadGo(stores, unit, hands);
            return;
        }

        if (!IsAtBuilding(unit, _buildingsById[end]))
        {
            return;
        }

        unit.Mover.Stop(this);
        if (!FinishHandling(unit, hands))
        {
            return;
        }

        unit.RepathCooldown = 0f;
        if (haul.IsPickedUp)
        {
            PutDownCargo(stores, unit, hands, haul);
            return;
        }

        stores.PickUp(unit.Id);
        (hands.CargoType, hands.CargoAmount) = (haul.Good, haul.Amount);
    }

    /// <summary>Nobody can fetch or take the load any more, or there is no time: what is in its hands stays on the ground for a hauler.</summary>
    private void LetLoadGo(LocalStores stores, UnitState unit, GatheringState hands)
    {
        stores.Cancel(unit.Id);
        unit.Mover.Stop(this);
        unit.RepathCooldown = 0f;
        if (hands is { HasCargo: true, CargoType: DefinitionId good })
        {
            Spill([new GoodAmount(good, hands.CargoAmount)], unit.Position);
            hands.CargoAmount = 0;
        }
    }

    /// <summary>Whether one more Cart may go onto the road, where a Side may only have so many there (<see cref="LimitCarts"/>); null where all may.</summary>
    private System.Func<CartState, bool>? CartLimits()
    {
        foreach (SideId side in _sides)
        {
            if (MostCartsOf(side) != null)
            {
                return MayJoinTraffic;
            }
        }

        return null;
    }

    private int? MostCartsOf(SideId side) => _cards.Count == 0 ? ResearchOf(side)?.MostCarts : EffectsFor<LimitCarts>(side).Select(limit => (int?)limit.Most).Min();

    private bool MayJoinTraffic(CartState cart)
    {
        if (MostCartsOf(cart.Side) is not int most)
        {
            return true;
        }

        int onRoad = 0;
        foreach (CartState other in _fleet!.Carts)
        {
            onRoad += other.Side == cart.Side && other.IsOnRoad ? 1 : 0;
        }

        return onRoad < most;
    }
}
