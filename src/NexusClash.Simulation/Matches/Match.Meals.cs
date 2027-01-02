using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using NexusClash.Simulation.Buildings;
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
        foreach (UnitState unit in EveryUnit())
        {
            if (unit.Side == side && unit.IsAlive)
            {
                eaters++;
                rate += IsOverworked(unit) ? 2 : 1;
                hungry += IsHungry(unit) ? 1 : 0;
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

    /// <summary>Counts everybody down to the next meal, and lets those look for one whose turn it is. A long shift that got on takes two ticks at once.</summary>
    private void TickMeals()
    {
        if (Mode.People == null)
        {
            return;
        }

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

            SendThoseDue(side, static unit => unit.Gathering != null, unit => IsFed(unit) ? !unit.Inside.IsNone && unit.Pack!.IsHungry : unit.TicksToMeal <= 0, LookForMeal);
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
            return table != null && LeaveCrewFor(unit, _buildingsById[table.Building], NeedKind.Food);
        }

        EntityId at = table?.Building ?? (IsHungry(unit) ? NearestForage(unit) : EntityId.None);
        if (!at.IsNone)
        {
            LeaveCart(unit);
        }

        Vector3 point;
        Vector3[]? path;
        if (table != null)
        {
            // The nearest may be where it finds no way to.
            at = NearestBuilding(unit, building => _stores!.At(building.Id) is BuildingStores other && FeedsPeople(other) && _stores.HasMeal(other) && KnowsTable(unit.Side, building.Id, building.Side), withWay: true, out point, out path, of: table.Side)?.Id ?? EntityId.None;
            if (at.IsNone)
            {
                return false;
            }
        }
        else if (at.IsNone || !TryPlanWalkForNeed(unit, at, out point, out path))
        {
            return false;
        }

        SetOffFor(unit, NeedKind.Food, at, point, path);
        return true;
    }

    /// <summary>
    /// <paramref name="unit"/> has a meal from <paramref name="table"/>. One that ate late is due again a little sooner, so that it eats as often as anybody.
    /// A fighter fills its Pack when it came for that, and eats at the table what no Pack holds, such as Bread, when there is nothing else.
    /// </summary>
    private void EatFrom(UnitState unit, BuildingStores table)
    {
        if (IsFed(unit) && unit.Weapon is Combat.WeaponState weapon && unit.NeedTrip != null)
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
                NoteTaken(unit.Side, choice.Good, picked);
                NoteMeal(unit.Side, choice.Good);
                _stores!.Note(GoodsFlow.Eaten, [new GoodAmount(choice.Good, picked)]);
                unit.TicksToMeal = TicksIn(Mode.People!.MealSeconds) * picked / choice.Amount;
            }
        }
    }

    /// <summary>The place of its Side nearest to <paramref name="unit"/> that has a meal, or under a law that says so one of another Side that its Team knows of; the first of equally near ones, null when none has.</summary>
    private BuildingStores? NearestTable(UnitState unit) => NearestTable(unit, at => at.Side == unit.Side)
        ?? (LearnedEffect<ShareTables>(unit.Side) == null ? null : NearestTable(unit, at => at.Side != SideId.Neutral && KnowsTable(unit.Side, at.Building, at.Side) && LearnedEffect<ShareTables>(at.Side) != null));

    private bool KnowsTable(SideId side, EntityId table, SideId owner) =>
        !Fog.Enabled || AreAllies(owner, side) || Fog.TeamOf(side).HasDiscoveredBuilding(table);

    private BuildingStores? NearestTable(UnitState unit, System.Func<BuildingStores, bool> counts) => NearestOf(_stores!.Buildings, at =>
        counts(at) && _stores.HasMeal(at) && FeedsPeople(at) ? FlatDistanceSquared(at.Position, unit.Position) : null);

    /// <summary>The nearest Deposit its Team found, not too far away, with something <paramref name="unit"/> eats; none without one.</summary>
    private EntityId NearestForage(UnitState unit)
    {
        GatheringRecord hands = Definitions.GetUnit(unit.Definition).Gathering!;
        Fog.TeamFog? fog = Fog.Enabled ? Fog.TeamOf(unit.Side) : null;
        ValueList<GoodAmount> eats = FactionOf(unit.Side).NeedFor(NeedKind.Food)!.Choices;
        float reach = Mode.People!.ForageReach * Mode.People.ForageReach;
        return NearestOf(_deposits.Near(unit.Position, Mode.People.ForageReach), deposit =>
            eats.Any(choice => choice.Good == deposit.Good) && hands.Gathers(deposit.Good) && deposit.IsForStations && IsGatherable(deposit) && fog?.HasDiscoveredDeposit(deposit.Id) != false
                && FlatDistanceSquared(deposit.Position, unit.Position) is float distance && distance < reach ? distance : null)?.Id ?? EntityId.None;
    }

    /// <summary>When each Unit eats next, and who is on its way to a meal, in entity-id order. Nothing at all in a mode without people.</summary>
    private void WalkMeals(IStateWalker walker)
    {
        if (Mode.People == null)
        {
            return;
        }

        foreach (UnitState unit in EveryUnit())
        {
            int ticks = unit.TicksToMeal;
            walker.Walk(ref ticks);
            unit.TicksToMeal = ticks;
            bool isAway = unit.NeedTrip != null;
            walker.Walk(ref isAway);
            unit.NeedTrip = !isAway ? null : walker.IsReading ? new NeedTrip() : unit.NeedTrip;
            unit.NeedTrip?.Walk(walker);
        }

        foreach (BuildingState building in _buildings)
        {
            building.Post.WalkKeeper(walker);
        }
    }
}

/// <summary>How a Side stands with its meals.</summary>
/// <param name="Meals">How many lie where people can eat them.</param>
/// <param name="Eaters">How many eat of them.</param>
/// <param name="Seconds">How long that lasts, as fast as they eat now.</param>
/// <param name="Hungry">How many went without for too long.</param>
public readonly record struct FoodState(int Meals, int Eaters, int Seconds, int Hungry);
