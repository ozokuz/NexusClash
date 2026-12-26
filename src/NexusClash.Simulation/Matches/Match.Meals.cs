using System.Collections.Generic;
using System.Numerics;
using NexusClash.Simulation.Buildings;
using NexusClash.Simulation.Carts;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Goods;
using NexusClash.Simulation.Units;

namespace NexusClash.Simulation.Matches;

/// <summary>
/// Meals in a Match mode with people (<see cref="PeopleRecord"/>), for the Units of a Faction that eats (<see cref="NeedKind.Food"/>). Each Unit counts down to its
/// next meal by itself. A Worker takes a break and walks to the nearest HQ, Depot or Granary that has one, never too many at once; whoever is inside a building or can't
/// leave what it does gets it brought when such a place is near. A fighter lives by its Pack alone, so that nobody eats twice: outside it fills that by itself
/// (Match.Supply.cs), inside it eats what is in there and then what is brought. With nothing in any store the hungry eat at a Deposit. Hunger makes people work slower and keeps
/// newcomers away; it kills nobody. In any other mode, and for any other Faction, none of this does anything.
/// </summary>
public sealed partial class Match
{
    /// <summary>True when the Units of <paramref name="side"/> eat.</summary>
    internal bool Eats(SideId side) => Mode.People != null && side != SideId.Neutral && FactionOf(side).NeedFor(NeedKind.Food) != null;

    private GoodAmounts OpeningFoodOf(FactionRecord faction) => faction.NeedFor(NeedKind.Food) != null ? Mode.People?.OpeningFood ?? [] : [];

    /// <summary>What the Units of <paramref name="side"/> have to eat and how many they are; null for one that doesn't eat.</summary>
    internal FoodState? FoodOf(SideId side)
    {
        if (!Eats(side))
        {
            return null;
        }

        int meals = 0;
        foreach (BuildingStores at in _stores!.Buildings)
        {
            meals += at.Side == side && KeepsFood(at) ? _stores.MealsAt(at) : 0;
        }

        int eaters = 0;
        int rate = 0;
        int hungry = 0;
        foreach (List<UnitState> units in new[] { _units, _unitsInside })
        {
            foreach (UnitState unit in units)
            {
                if (unit.Side == side && unit.IsAlive)
                {
                    eaters++;
                    rate += IsOverworked(unit) ? 2 : 1;
                    hungry += IsHungry(unit) ? 1 : 0;
                }
            }
        }

        return new FoodState(meals, eaters, (int)((long)meals * Mode.People!.MealSeconds * 1000 / RationsOf(side).UsePerMille / SimMath.Max(1, rate)), hungry);
    }

    /// <summary>True when <paramref name="side"/> has a meal in store, with <paramref name="isOpen"/> one that somebody could eat now; and for one that doesn't eat.</summary>
    internal bool HasFood(SideId side, bool isOpen = false)
    {
        if (!Eats(side))
        {
            return true;
        }

        foreach (BuildingStores at in _stores!.Buildings)
        {
            if (at.Side == side && _stores.HasMeal(at) && (isOpen ? FeedsPeople(at) : KeepsFood(at)))
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>
    /// True for one that went without its meal for too long: it works slower until it has one. A fighter is hungry when it ate the last of its Pack: it attacks
    /// slowly too, and doesn't recover.
    /// </summary>
    internal bool IsHungry(UnitState unit) => IsFed(unit) ? unit.Pack!.IsHungry
        : unit.Gathering != null && unit.TicksToMeal < 0 && Eats(unit.Side) && unit.TicksToMeal <= -TicksIn(Mode.People!.HungryAfterSeconds);

    private float HungerFactorOf(UnitState unit) => IsHungry(unit) ? Mode.People!.HungrySpeed : 1f;

    /// <summary>True for one whose long shift goes on: it eats for two.</summary>
    private bool IsOverworked(UnitState unit) =>
        !unit.Inside.IsNone && _buildingsById.TryGetValue(unit.Inside, out BuildingState? building) && building.Works.IsLongShift;

    /// <summary>True for a finished building where people of its Side can eat now: not one that burns, and no HQ that is closed for its next Tier.</summary>
    private bool FeedsPeople(BuildingStores at) => KeepsFood(at) && _buildingsById[at.Building].IsOperational;

    /// <summary>True for a finished building whose food counts for its Side, whether anybody gets it right now or not.</summary>
    private bool KeepsFood(BuildingStores at) =>
        at.Table != null && _buildingsById.TryGetValue(at.Building, out BuildingState? building) && building is { IsAlive: true, IsDeconstructing: false, Conditions.IsBroken: false };

    private static int TicksIn(float seconds) => (int)(seconds * TickRate.TicksPerSecond);

    /// <summary>When a new Unit eats first: it comes fed for half a meal at least, and no two in a row want theirs together.</summary>
    private int FirstMealOf(UnitState unit)
    {
        int meal = TicksIn(Mode.People?.MealSeconds ?? 0);
        return (meal / 2) + (int)(((ulong)unchecked((uint)unit.Id.Value * 2654435769u) * (ulong)meal) >> 32);
    }

    /// <summary>Counts everybody down to the next meal, and lets those look for one whose turn it is. A long shift that got on takes two ticks at once.</summary>
    private void TickMeals()
    {
        if (Mode.People is not PeopleRecord rules)
        {
            return;
        }

        int look = SimMath.Max(1, TicksIn(rules.LookSeconds));
        foreach (UnitState unit in _unitsInside)
        {
            int ticks = IsOverworked(unit) && _buildingsById[unit.Inside].Works.HasWorked ? 2 : 1;
            ticks = RationedTicks(unit.Side, ticks);
            if (FedBy(unit) is not (PackState pack, UpkeepRecord food))
            {
                unit.TicksToMeal -= ticks;
                continue;
            }

            pack.Digest(ticks);
            EatWhenHungry(_stores!, pack, food);
        }

        foreach (UnitState unit in _units)
        {
            unit.TicksToMeal -= IsFed(unit) ? 0 : RationedTicks(unit.Side, 1);
        }

        foreach (SideId side in _sides)
        {
            if (!Eats(side))
            {
                continue;
            }

            // Whoever sets off changes the lists.
            List<UnitState> due = [];
            int workers = 0;
            int away = 0;
            foreach (List<UnitState> units in new[] { _units, _unitsInside })
            {
                foreach (UnitState unit in units)
                {
                    if (unit.Side != side || !unit.IsAlive)
                    {
                        continue;
                    }

                    workers += unit.Gathering != null ? 1 : 0;
                    away += unit.Meal != null ? 1 : 0;
                    bool isDue = IsFed(unit) ? !unit.Inside.IsNone && unit.Pack!.IsHungry : unit.TicksToMeal <= 0;
                    if (isDue && unit.Meal == null && (_tick + unit.Id.Value) % look == 0)
                    {
                        due.Add(unit);
                    }
                }
            }

            int most = SimMath.Max(1, (int)(workers * rules.AtTableShare));
            foreach (UnitState unit in due)
            {
                away += LookForMeal(unit, mayLeave: away < most) ? 1 : 0;
            }
        }
    }

    /// <summary><paramref name="unit"/> wants a meal: it eats where it is, or sets off for one; true when it did that. Nobody sets off while the bell is on, and no crew goes out into a Storm.</summary>
    private bool LookForMeal(UnitState unit, bool mayLeave)
    {
        bool isInside = !unit.Inside.IsNone;
        bool canLeave = !IsBellOn(unit.Side) && (isInside ? !IsStormOn && CanLeaveCrew(unit) : CanLeaveWork(unit));
        BuildingStores? table = NearestTable(unit);
        bool isServed = table != null && (isInside && EatsFromCellar(unit) || Movement.UnitMover.FlatDistance(table.Position, unit.Position) <= Mode.Stores!.DepotReach);
        if (table != null && ((isServed && (isInside || !canLeave)) || (!isInside && IsAtBuilding(unit, _buildingsById[table.Building]))))
        {
            EatFrom(unit, table);
            return false;
        }

        if (!mayLeave || !canLeave)
        {
            return false;
        }

        if (isInside)
        {
            return table != null && LeaveCrewFor(unit, _buildingsById[table.Building], isForCare: false);
        }

        EntityId at = table?.Building ?? (IsHungry(unit) ? NearestForage(unit) : EntityId.None);
        if (!at.IsNone && _fleet is Carts.CartFleet fleet && fleet.CartOf(unit.Id) is CartState cart)
        {
            ReleasePuller(fleet, cart);
        }

        Vector3 point;
        Vector3[]? path;
        if (table != null)
        {
            // The nearest may be where it finds no way to.
            at = NearestBuilding(unit, building => _stores!.At(building.Id) is BuildingStores other && FeedsPeople(other) && _stores.HasMeal(other), withWay: true, out point, out path)?.Id ?? EntityId.None;
            if (at.IsNone)
            {
                return false;
            }
        }
        else if (at.IsNone || !TryPlanWalkToMeal(unit, at, out point, out path))
        {
            return false;
        }

        bool hasWork = unit.IsWorking || IsHauler(unit.Id) || HasRoadJob(unit.Id);
        PutWorkDown(unit);
        unit.Meal = new MealTrip(at) { Back = hasWork ? null : unit.Position };
        WalkPlanned(unit, point, path);
        return true;
    }

    /// <summary>One of a crew that no meal is brought to, or that is due for care, goes to <paramref name="table"/> for its own, while the others work on.</summary>
    private bool LeaveCrewFor(UnitState unit, BuildingState table, bool isForCare)
    {
        BuildingState building = _buildingsById[unit.Inside];
        LeaveBuilding(unit, building);
        if (!TryPlanWalkTo(unit, table, out Vector3 point, out Vector3[]? path))
        {
            StartCrew(unit, building.Id);
            return false;
        }

        unit.Meal = new MealTrip(table.Id) { Crew = building.Id, IsForCare = isForCare };
        WalkPlanned(unit, point, path);
        return true;
    }

    private bool CanLeaveCrew(UnitState unit)
    {
        if ((unit.Gathering == null && !IsFed(unit)) || unit.Retraining != null || !IsOfCrew(unit) || !_buildingsById.TryGetValue(unit.Inside, out BuildingState? building) || CrewMemberOf(building, unit.Definition) == null)
        {
            return false;
        }

        foreach (UnitState other in _units)
        {
            if (other.Meal?.Crew == building.Id || other.Crewing == building.Id)
            {
                return false;
            }
        }

        return true;
    }

    /// <summary>True for a Worker outside that can take a break: it stands idle or does a job it can go back to. One that was sent somewhere gets there first.</summary>
    private bool CanLeaveWork(UnitState unit) =>
        unit is { Gathering: not null, Hero: null, Muster: null, Retraining: null, Refuge: null, Hurt: null or { Bed.IsNone: true }, Crewing.IsNone: true, CanWork: true, Stealing: null or { IsUnderWay: false }, Weapon: null or { Order: Combat.CombatOrder.Idle } }
        && (!IsPuller(unit.Id) || WaitsWithCart(unit)) && !HasStakeErrand(unit.Id) && !IsAwayForItself(unit) && !IsRacing(unit.Id) && WheelOf(unit.Id).IsNone
        && (!unit.Mover.IsMoving || unit.IsWorking || IsHauler(unit.Id) || HasRoadJob(unit.Id));

    /// <summary>True for one that pulls a Cart which stands and waits: somebody else takes it on.</summary>
    private bool WaitsWithCart(UnitState unit) =>
        _fleet?.CartOf(unit.Id)?.Activity is CartActivity.WaitsForGoods or CartActivity.WaitsForKeep or CartActivity.WaitsForRoom or CartActivity.NoRoad or CartActivity.WaitsOutStorm or CartActivity.WaitsForConvoy;

    /// <summary>What it does counts as not begun at its place, so that it walks back there before it goes on.</summary>
    private static void PutWorkDown(UnitState unit)
    {
        if (unit.Gathering is { Phase: GatheringPhase.Gathering } gathering)
        {
            gathering.Phase = GatheringPhase.MovingToDeposit;
        }

        if (unit.Builder is { Phase: BuilderPhase.Building } builder)
        {
            builder.Phase = BuilderPhase.MovingToConstructionSite;
        }
    }

    /// <summary>One tick of a Worker on its break: the walk, the meal, and back.</summary>
    private void TickMealTrip(UnitState unit, MealTrip trip)
    {
        bool isForage = _depositsById.TryGetValue(trip.At, out DepositState? deposit);
        BuildingStores? table = isForage ? null : _stores!.At(trip.At);
        NeedRecord? care = trip.IsForCare ? CareOf(unit.Side) : null;
        if (trip.IsForCare ? care == null || !_buildingsById.TryGetValue(trip.At, out BuildingState? keeper) || !keeper.IsOperational || !HasCareFor(keeper, care)
            : isForage ? !IsGatherable(deposit!) || HasFood(unit.Side, isOpen: true) : table == null || !FeedsPeople(table) || !_stores!.HasMeal(table))
        {
            EndMealTrip(unit, trip);
            return;
        }

        bool isThere = isForage
            ? IsWithinReach(unit, ClosestEdgePoint(deposit!.Position, Settings.DepositFootprint, unit.Position), InteractionReachOf(unit))
            : IsAtBuilding(unit, _buildingsById[trip.At]);
        if (!isThere)
        {
            if (!unit.Mover.IsMoving && unit.RepathCooldown <= 0f)
            {
                unit.RepathCooldown = Definitions.Rules.WorkerRepathSeconds;
                if (!TryPlanWalkToMeal(unit, trip.At, out Vector3 point, out Vector3[]? path))
                {
                    EndMealTrip(unit, trip);
                    return;
                }

                WalkPlanned(unit, point, path);
            }

            return;
        }

        unit.Mover.Stop(this);
        if (trip.Chew() < TicksIn(Mode.People!.EatSeconds))
        {
            return;
        }

        if (care != null)
        {
            UseCareOn(unit, _buildingsById[trip.At], care);
        }
        else if (isForage)
        {
            EatAt(unit, deposit!);
        }
        else
        {
            EatFrom(unit, table!);
        }

        EndMealTrip(unit, trip);
    }

    /// <summary>Back to work, inside or out, or to where it stood.</summary>
    private void EndMealTrip(UnitState unit, MealTrip trip)
    {
        unit.Meal = null;
        unit.RepathCooldown = 0f;
        unit.Mover.Stop(this);
        if (!trip.Crew.IsNone)
        {
            StartCrew(unit, trip.Crew);
        }
        else if (trip.Back is Vector3 place)
        {
            unit.Mover.TryMoveTo(this, place, ResolveMoveStoppingDistance(-1f), 1f);
        }
    }

    private bool TryPlanWalkToMeal(UnitState unit, EntityId at, out Vector3 point, out Vector3[]? path) => _depositsById.TryGetValue(at, out DepositState? deposit)
        ? TryFindInteractionPoint(unit, deposit.Position, Settings.DepositFootprint, InteractionReachOf(unit), out point, out path)
        : TryPlanWalkTo(unit, _buildingsById[at], out point, out path);

    /// <summary>
    /// <paramref name="unit"/> has a meal from <paramref name="table"/>. One that ate late is due again a little sooner, so that it eats as often as anybody.
    /// A fighter fills its Pack when it came for that, and eats at the table what no Pack holds, such as Bread, when there is nothing else.
    /// </summary>
    private void EatFrom(UnitState unit, BuildingStores table)
    {
        if (IsFed(unit) && unit.Weapon is Combat.WeaponState weapon && unit.Meal != null)
        {
            FillPack(_stores!, unit, weapon, table.Building);
            if (!unit.Pack!.IsHungry)
            {
                return;
            }
        }

        if (_stores!.TryEat(table) is DefinitionId eaten)
        {
            NoteMeal(unit.Side, eaten);
            if (IsFed(unit))
            {
                unit.Pack!.Eat();
                return;
            }

            unit.TicksToMeal = TicksIn(Mode.People!.MealSeconds) + SimMath.Clamp(unit.TicksToMeal, -TicksIn(Mode.People.HungryAfterSeconds), 0);
        }
    }

    /// <summary>It eats what it picks: a whole meal where there is one, else for as long as that lasts.</summary>
    private void EatAt(UnitState unit, DepositState deposit)
    {
        foreach (GoodAmount choice in FactionOf(unit.Side).NeedFor(NeedKind.Food)!.Choices)
        {
            if (choice.Good == deposit.Good && Extract(deposit, choice.Amount) is > 0 and int picked)
            {
                NoteGathered(choice.Good, picked);
                NoteMeal(unit.Side, choice.Good);
                _stores!.Note(GoodsFlow.Eaten, [new GoodAmount(choice.Good, picked)]);
                unit.TicksToMeal = TicksIn(Mode.People!.MealSeconds) * picked / choice.Amount;
            }
        }
    }

    /// <summary>The place of its Side nearest to <paramref name="unit"/> that has a meal; the first of equally near ones, null when none has.</summary>
    private BuildingStores? NearestTable(UnitState unit)
    {
        BuildingStores? nearest = null;
        float closest = float.PositiveInfinity;
        foreach (BuildingStores at in _stores!.Buildings)
        {
            if (at.Side == unit.Side && _stores.HasMeal(at) && FeedsPeople(at) && FlatDistanceSquared(at.Position, unit.Position) is float distance && distance < closest)
            {
                (nearest, closest) = (at, distance);
            }
        }

        return nearest;
    }

    /// <summary>The nearest Deposit its Team found, not too far away, with something <paramref name="unit"/> eats; none without one.</summary>
    private EntityId NearestForage(UnitState unit)
    {
        GatheringRecord hands = Definitions.GetUnit(unit.Definition).Gathering!;
        Fog.TeamFog? fog = Fog.Enabled ? Fog.TeamOf(unit.Side) : null;
        EntityId nearest = EntityId.None;
        float closest = Mode.People!.ForageReach * Mode.People.ForageReach;
        foreach (GoodAmount choice in FactionOf(unit.Side).NeedFor(NeedKind.Food)!.Choices)
        {
            foreach (DepositState deposit in _deposits)
            {
                if (deposit.Good == choice.Good && hands.Gathers(deposit.Good) && IsGatherable(deposit) && fog?.HasDiscoveredDeposit(deposit.Id) != false
                    && FlatDistanceSquared(deposit.Position, unit.Position) is float distance && distance < closest)
                {
                    (nearest, closest) = (deposit.Id, distance);
                }
            }
        }

        return nearest;
    }

    /// <summary>When each Unit eats next, and who is on its way to a meal, in entity-id order. Nothing at all in a mode without people.</summary>
    private void WalkMeals(IStateWalker walker)
    {
        if (Mode.People == null)
        {
            return;
        }

        foreach (List<UnitState> units in new[] { _units, _unitsInside })
        {
            foreach (UnitState unit in units)
            {
                int ticks = unit.TicksToMeal;
                walker.Walk(ref ticks);
                unit.TicksToMeal = ticks;
                bool isAway = unit.Meal != null;
                walker.Walk(ref isAway);
                unit.Meal = !isAway ? null : walker.IsReading ? new MealTrip() : unit.Meal;
                unit.Meal?.Walk(walker);
            }
        }
    }
}

/// <summary>How a Side stands with its meals.</summary>
/// <param name="Meals">How many lie where people can eat them.</param>
/// <param name="Eaters">How many eat of them.</param>
/// <param name="Seconds">How long that lasts, as fast as they eat now.</param>
/// <param name="Hungry">How many went without for too long.</param>
public readonly record struct FoodState(int Meals, int Eaters, int Seconds, int Hungry);
