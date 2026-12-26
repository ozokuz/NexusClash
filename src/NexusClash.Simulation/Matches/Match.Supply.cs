using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using NexusClash.Simulation.Buildings;
using NexusClash.Simulation.Combat;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Goods;
using NexusClash.Simulation.Orders;
using NexusClash.Simulation.Units;

namespace NexusClash.Simulation.Matches;

/// <summary>
/// Packs in a Match mode with supply (<see cref="SupplyRecord"/>): fighters eat what they carry, and fill up with shots and meals at any
/// Out-tray or Depot of their Side. One that runs out is weaker and never dies of it: without shots it strikes by hand, and hungry it attacks
/// slowly and doesn't recover. The trips are Rearm trips (Match.Rearm.cs), and Auto-rearm is the one rule by which anybody's fighters, a Bot's
/// too, make them by themselves: when a Magazine runs empty in a fight, and otherwise when an Idle one looks after its Pack every few seconds.
/// </summary>
public sealed partial class Match
{
    /// <summary>To how many buildings one looks for a path at a time.</summary>
    private const int SupplyPaths = 3;

    private readonly List<(float Distance, BuildingState Building)> _supplyPlaces = [];

    /// <summary>True for a Unit that can fill something at a building: a Magazine, or a Pack with food.</summary>
    internal bool CanRearm(UnitState unit) => unit.Weapon != null && (unit.HasMagazine || FedBy(unit) != null);

    /// <summary>True when nothing more fits into its Magazine and its Pack.</summary>
    internal bool IsSupplied(UnitState unit) => unit.Weapon is null or { IsMagazineFull: true } && FedBy(unit) is not { Pack.RoomForMeals: > 0 };

    /// <summary>True for a fighter that has nothing left to eat. It attacks slowly and its HP don't come back then.</summary>
    internal bool IsOutOfMeals(UnitState unit) => FedBy(unit) is { Pack.IsHungry: true };

    /// <summary>
    /// For how many seconds <paramref name="unit"/> goes on as it is without coming home; null for one that needs nothing. Shots don't count: they last until
    /// there is a fight. Whatever else runs out with time belongs in here, the least of them counts.
    /// </summary>
    internal int? SecondsOfSupplyOf(UnitState unit)
    {
        int? food = FedBy(unit) is { Pack: PackState pack } ? pack.TicksOfFood / TickRate.TicksPerSecond : null;
        return Mode.Batteries == null || unit.Battery is not BatteryState battery ? food : SimMath.Min(food ?? int.MaxValue, (int)battery.SecondsLeft);
    }

    /// <summary>Leaves <paramref name="unit"/> with <paramref name="seconds"/> of its meal and no more in its Pack; the rest is used up. Staging and tests.</summary>
    public void SetFed(EntityId unit, float seconds)
    {
        if (_unitsById.TryGetValue(unit, out UnitState? fighter) && fighter.Pack is PackState pack && _stores is LocalStores stores)
        {
            stores.Note(GoodsFlow.Used, MealsOf(fighter));
            (pack.Meals, pack.OtherMeals) = (0, 0);
            pack.SetFed((int)(seconds * TickRate.TicksPerSecond));
        }
    }

    /// <summary>The Pack of a Unit that eats and what it eats; null for one that never does.</summary>
    private (PackState Pack, UpkeepRecord Food)? FedBy(UnitState unit) => unit.Pack is PackState pack && FactionOf(unit.Side).Food is UpkeepRecord food ? (pack, food) : null;

    private bool IsFed(UnitState unit) => FedBy(unit) != null;

    /// <summary>How fast it attacks for having eaten or not.</summary>
    private float FedAttackSpeedOf(UnitState unit) => Mode.Supply is SupplyRecord rules && IsOutOfMeals(unit) ? rules.HungryAttackSpeed : 1f;

    private GoodAmounts MealsOf(UnitState unit) => FedBy(unit) is (PackState pack, UpkeepRecord food)
        ? [new GoodAmount(food.Good, pack.Meals), .. food.OtherGood is DefinitionId other ? new[] { new GoodAmount(other, pack.OtherMeals) } : []]
        : [];

    /// <summary>One tick of a fighter outside: it digests, eats, and every few seconds looks after its Pack.</summary>
    private void TickPack(UnitState unit)
    {
        if (unit.Pack is not PackState pack || Mode.Supply is not SupplyRecord rules || unit.Weapon is not WeaponState combat || _stores is not LocalStores stores)
        {
            return;
        }

        if (FactionOf(unit.Side).Food is UpkeepRecord food)
        {
            pack.Digest(UsedAtPost(unit, 1));
            EatWhenHungry(stores, pack, food);
        }

        int ticks = SimMath.Max(1, (int)(rules.LookSeconds * TickRate.TicksPerSecond));
        if ((_tick + unit.Id.Value) % ticks != 0 || IsSupplied(unit) || combat.Order is CombatOrder.Rearming or CombatOrder.WaitingForAmmo)
        {
            return;
        }

        foreach (BuildingState building in _buildings)
        {
            if (building.Side == unit.Side && DistanceToEdge(building, unit.Position) <= rules.FillReach && HasSupplyFor(unit, building, onlyUrgent: false))
            {
                FillPack(stores, unit, combat, building.Id);
            }
        }

        if (IsSupplied(unit) || !combat.AutoRearm || _tick < pack.LookAgain || !IsFreeToFetch(unit))
        {
            return;
        }

        bool isUrgent = NeedsSupply(unit);
        if (isUrgent || unit.SecondsSinceLastDamage >= Definitions.Rules.RecoveryDelaySeconds)
        {
            SendForSupply(unit, combat, isUrgent ? float.PositiveInfinity : rules.NearReach);
        }
    }

    private static void EatWhenHungry(LocalStores stores, PackState pack, UpkeepRecord food)
    {
        if (!pack.IsHungry || pack.Meals + pack.OtherMeals <= 0)
        {
            return;
        }

        DefinitionId eaten = food.Good;
        if (pack.Meals <= 0 && food.OtherGood is DefinitionId other)
        {
            eaten = other;
            pack.OtherMeals--;
        }
        else
        {
            pack.Meals--;
        }

        pack.Eat();
        stores.Note(GoodsFlow.Eaten, [new GoodAmount(eaten, 1)]);
    }

    /// <summary>True when it is hungry or has an empty Magazine: what it goes home for from anywhere.</summary>
    private bool NeedsSupply(UnitState unit) => IsOutOfMeals(unit) || unit.Weapon is { IsLoaded: false };

    /// <summary>True for one that is Idle whether it recovers at an HQ or not, and that nothing keeps where it is. Whoever is a fighter only for a while goes for shots alone, once it has none.</summary>
    private bool IsFreeToFetch(UnitState unit) => unit is { Neutral: null, Queue.Count: 0 } and ({ Muster: null } or { Weapon.IsLoaded: false }) && unit.Hero is not ({ IsDrumming: true } or { IsGutting: true })
        && IsStandingIdle(unit) && !HasCurrentOrder(unit);

    /// <summary>An Idle fighter goes to fill its Pack, and back to where it stood.</summary>
    private void SendForSupply(UnitState unit, WeaponState combat, float within)
    {
        Vector3 post = unit.Position;
        if (TryBeginSupplyTrip(unit, combat, EntityId.None, within) && combat.Order != CombatOrder.Idle)
        {
            unit.Queue.Append(new QueuedOrder(UnitOrderKind.AttackMove, post, EntityId.None, Definitions.Rules.CombatStoppingDistance));
        }
    }

    /// <summary>
    /// Sends <paramref name="unit"/> to the nearest building within <paramref name="within"/> metres that has what it lacks, and first of all what it is out of. It goes back to
    /// <paramref name="resume"/> afterwards. False when it can reach none; then it doesn't look again for a while.
    /// </summary>
    private bool TryBeginSupplyTrip(UnitState unit, WeaponState combat, EntityId resume, float within = float.PositiveInfinity)
    {
        if (unit.Pack is not PackState pack || Mode.Supply is not SupplyRecord rules)
        {
            return false;
        }

        if (!TryFindSupply(unit, combat, within, out EntityId place, out bool inReach, out Vector3 point, out Vector3[]? path))
        {
            LookAgainLater(pack, rules);
            return false;
        }

        combat.ClearOrder();
        combat.ResumeTarget = !resume.IsNone && TryGetTarget(resume, out _) ? resume : EntityId.None;
        combat.RearmStation = place;
        combat.Order = CombatOrder.Rearming;
        pack.IsOwnTrip = true;
        if (inReach)
        {
            unit.Mover.Stop(this);
            TryReload(unit, combat);
        }
        else
        {
            unit.Mover.TryMoveToValidated(this, point, path, Definitions.Rules.CombatStoppingDistance);
        }

        return true;
    }

    private void LookAgainLater(PackState pack, SupplyRecord rules) => pack.LookAgain = _tick + (long)(rules.WaitSeconds * TickRate.TicksPerSecond);

    /// <summary>The nearest building within <paramref name="within"/> metres that <paramref name="unit"/> can reach and that has what it is out of, or what it lacks when it is out of nothing.</summary>
    private bool TryFindSupply(UnitState unit, WeaponState combat, float within, out EntityId place, out bool inReach, out Vector3 point, out Vector3[]? path)
    {
        (place, inReach, point, path) = (EntityId.None, false, unit.Position, null);
        bool onlyUrgent = NeedsSupply(unit);
        _supplyPlaces.Clear();
        foreach (BuildingState building in _buildings)
        {
            float distance = building.Side == unit.Side ? DistanceToEdge(building, unit.Position) : float.PositiveInfinity;
            if (building.Side == unit.Side && distance <= within && HasSupplyFor(unit, building, onlyUrgent))
            {
                _supplyPlaces.Add((distance, building));
            }
        }

        _supplyPlaces.Sort((a, b) => a.Distance != b.Distance ? a.Distance.CompareTo(b.Distance) : a.Building.Id.CompareTo(b.Building.Id));
        for (int i = 0; i < SimMath.Min(SupplyPaths, _supplyPlaces.Count); i++)
        {
            (float distance, BuildingState building) = _supplyPlaces[i];
            inReach = distance <= combat.RearmReach + Definitions.Rules.RearmReachTolerance;
            if (inReach || TryFindInteractionPoint(unit, building.Position, building.Footprint, combat.RearmReach, out point, out path))
            {
                place = building.Id;
                return true;
            }
        }

        return false;
    }

    /// <summary>True when <paramref name="building"/> has something <paramref name="unit"/> lacks, or with <paramref name="onlyUrgent"/> something it is out of.</summary>
    private bool HasSupplyFor(UnitState unit, BuildingState building, bool onlyUrgent)
    {
        if (!building.IsOperational || _stores is not LocalStores stores)
        {
            return false;
        }

        if (unit.Weapon is { IsMagazineFull: false } weapon && !(onlyUrgent && weapon.IsLoaded) && WeaponGoodOf(unit) is DefinitionId shot && SupplyIn(stores, building, shot) > 0)
        {
            return true;
        }

        return FedBy(unit) is (PackState { RoomForMeals: > 0 } pack, UpkeepRecord food) && !(onlyUrgent && !pack.IsHungry)
            && (SupplyIn(stores, building, food.Good) > 0 || (food.OtherGood is DefinitionId other && SupplyIn(stores, building, other) > 0));
    }

    /// <summary>True for a building where a <paramref name="job"/> may be sent to fill its Magazine and Pack: any Depot, and what makes or offers something for it.</summary>
    private bool OffersSupplyTo(UnitRecord job, SideId side, BuildingState building)
    {
        if (job.Pack == null || _stores?.At(building.Id) is not BuildingStores at)
        {
            return false;
        }

        BuildingRecord record = Definitions.GetBuilding(building.Definition);
        UpkeepRecord? food = FactionOf(side).Food;
        return at.Depot != null || ServesPosts(record) || at.OnShelf != null || (at.Larder != null && food != null) || Fits(record.RearmGood) || (at.OutTray != null && _stores.LimitsOf(at.OutTray).Any(limit => Fits(limit.Good)));

        bool Fits(DefinitionId? good) => good != null && (good == job.Weapon?.Magazine?.Good || good == food?.Good || good == food?.OtherGood);
    }

    /// <summary>Takes what fits into its Magazine and its Pack out of <paramref name="place"/>. Shots count as used once they are loaded, as in every Match mode; meals when they are eaten.</summary>
    private void FillPack(LocalStores stores, UnitState unit, WeaponState combat, EntityId place)
    {
        if (WeaponGoodOf(unit) is DefinitionId shot)
        {
            int loaded = TakeSupplyFrom(stores, place, shot, combat.MagazineCapacity - combat.Ammo);
            combat.Ammo += loaded;
            stores.Note(GoodsFlow.Used, [new GoodAmount(shot, loaded)]);
            combat.Stop = combat.IsLoaded ? CombatStop.None : combat.Stop;
        }

        if (FedBy(unit) is (PackState pack, UpkeepRecord food))
        {
            pack.Meals += TakeSupplyFrom(stores, place, food.Good, pack.RoomForMeals);
            pack.OtherMeals += food.OtherGood is DefinitionId other ? TakeSupplyFrom(stores, place, other, pack.RoomForMeals) : 0;
            EatWhenHungry(stores, pack, food);
        }
    }

    /// <summary>
    /// A fighter with a Pack stands at the building it was going to: it takes what is there and goes on. One that came by itself and is still out of shots
    /// or food tries the next building, and then goes on as it is; one its player sent waits for shots. Whoever came for nothing doesn't look again for a
    /// while: a hungry army would walk to and fro after every single meal otherwise.
    /// </summary>
    private void FillPackOnTrip(UnitState unit, WeaponState combat, PackState pack)
    {
        if (_stores is not LocalStores stores || Mode.Supply is not SupplyRecord rules)
        {
            return;
        }

        if (pack.IsOwnTrip && !(_buildingsById.TryGetValue(combat.RearmStation, out BuildingState? place) && HasSupplyFor(unit, place, onlyUrgent: false)))
        {
            LookAgainLater(pack, rules);
        }

        FillPack(stores, unit, combat, combat.RearmStation);
        bool goesOn = pack.IsOwnTrip ? !NeedsSupply(unit) || (combat.IsLoaded && !combat.ResumeTarget.IsNone) : IsRearmSatisfied(combat);
        if (goesOn)
        {
            ResumeAfterRearm(unit, combat);
        }
        else if (!pack.IsOwnTrip)
        {
            WaitForAmmo(unit, combat);
        }
        else if (!TryBeginSupplyTrip(unit, combat, combat.ResumeTarget))
        {
            ResumeAfterRearm(unit, combat);
        }
    }

    /// <summary>
    /// The Magazine of a fighter with a stick is empty: with Auto-rearm on it goes for more when it can reach some, and carries on after that with what it
    /// was doing. Otherwise it goes on by hand, and looks again in a while.
    /// </summary>
    private void GoOnWithoutShots(UnitState unit, WeaponState combat, EntityId targetToResume, bool resumeAttackMove)
    {
        if (MayGoForShots(unit, combat))
        {
            Vector3 onTo = resumeAttackMove ? combat.AttackMovePoint : unit.Position;
            float stopping = resumeAttackMove ? combat.AttackMoveStoppingDistance : Definitions.Rules.CombatStoppingDistance;
            if (TryBeginSupplyTrip(unit, combat, targetToResume))
            {
                if (combat.ResumeTarget.IsNone && combat.Order != CombatOrder.Attacking)
                {
                    unit.Queue.Prepend(new QueuedOrder(UnitOrderKind.AttackMove, onTo, EntityId.None, stopping));
                }

                return;
            }
        }

        // An Attack-move that stood to shoot walks on, and an Attack goes up to its target.
        combat.AttackMoveHalted |= combat.Order == CombatOrder.AttackMoving;
        combat.Target = combat.Order == CombatOrder.Attacking && !targetToResume.IsNone ? CombatTarget.Live(targetToResume) : combat.Target;
        CombatStop reason = combat.AutoRearm ? CombatStop.NoReachableMunitionsFactory : CombatStop.MagazineEmpty;
        if (combat.Stop != reason)
        {
            combat.Stop = reason;
            _tickEvents.Add(new CombatStopped(_tick, unit.Side, unit.Position, unit.Id, reason));
        }
    }

    /// <summary>True for a fighter with an empty Magazine that may set off for shots now: it does so by itself, and didn't just find none.</summary>
    private bool MayGoForShots(UnitState unit, WeaponState combat) => combat is { IsLoaded: false, AutoRearm: true } && unit.Pack is PackState pack && _tick >= pack.LookAgain;

    /// <summary>True when a weapon has to stop for its empty Magazine: always, but for one with a stick only when it may go for shots.</summary>
    private bool RanDry(UnitState unit, WeaponState combat) => !combat.IsLoaded && (!combat.CanStrike || MayGoForShots(unit, combat));

    /// <summary>Puts the meals in <paramref name="unit"/>'s Pack back into its Side's stores: it is about to become somebody who carries none.</summary>
    private void HandInMeals(UnitState unit)
    {
        foreach (GoodAmount meals in MealsOf(unit))
        {
            _stores?.PutAway(unit.Side, GoodsContext.At(unit.Position), meals.Good, meals.Amount);
        }

        if (unit.Pack is PackState pack)
        {
            (pack.Meals, pack.OtherMeals) = (0, 0);
        }
    }

    /// <summary>What haulers bring first to <paramref name="depot"/>; null when it isn't at the front.</summary>
    internal LocalStores.FrontNeeds? FrontNeedsOf(BuildingStores depot)
    {
        if (!depot.IsFront || Mode.Supply is not SupplyRecord rules)
        {
            return null;
        }

        FactionRecord faction = FactionOf(depot.Side);
        List<DefinitionId> shots = [];
        foreach (DefinitionId id in (IEnumerable<DefinitionId>)[faction.Hq, .. faction.Buildings])
        {
            BuildingRecord building = Definitions.GetBuilding(id);
            foreach (DefinitionId? good in new[] { building.RearmGood, building.WeaponGood })
            {
                if (good is DefinitionId shot && !shots.Contains(shot))
                {
                    shots.Add(shot);
                }
            }
        }

        UpkeepRecord? food = faction.Food;
        return new LocalStores.FrontNeeds([.. shots], rules.FrontShots, food == null ? [] : food.OtherGood is DefinitionId other ? [food.Good, other] : [food.Good], rules.FrontFood, rules.FrontReach);
    }

    private OrderOutcome SubmitSetFront(SideId issuer, MatchOrder order, OrderTag tag)
    {
        OrderRejection rejection = ValidateOwnBuilding(issuer, order.Target, out BuildingState? building);
        BuildingStores? depot = _stores?.At(order.Target);
        if (rejection == OrderRejection.None)
        {
            rejection = depot?.Depot == null || building == null || IsHq(building) ? OrderRejection.NotADepot
                : Mode.Supply == null || order.Value is not (0 or 1) ? OrderRejection.InvalidOrder
                : depot.IsFront == (order.Value == 1) ? OrderRejection.AlreadySet
                : OrderRejection.None;
        }

        if (rejection != OrderRejection.None || depot == null)
        {
            return OrderOutcome.Refuse(tag, order.Kind, rejection);
        }

        depot.IsFront = order.Value == 1;
        return new OrderOutcome(tag, order.Kind, OrderRejection.None, Accepted: 1);
    }

    /// <summary>What Units carry in their Packs and buildings have paid for to mend. Nothing at all in a mode without supply.</summary>
    private void WalkSupply(IStateWalker walker)
    {
        if (Mode.Supply == null)
        {
            return;
        }

        foreach (BuildingState building in _buildings)
        {
            building.WalkMending(walker);
        }

        foreach (UnitState unit in EveryUnit())
        {
            unit.WalkPack(walker);
            if (walker.IsReading)
            {
                unit.Weapon?.TakeStick(Definitions.GetUnit(unit.Definition).Weapon?.Stick);
            }
        }
    }
}
