using System.Collections.Generic;
using NexusClash.Simulation.Buildings;
using NexusClash.Simulation.Carts;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Goods;
using NexusClash.Simulation.Units;

namespace NexusClash.Simulation.Matches;

/// <summary>
/// Goods that are used on Units (<see cref="NeedKind.Care"/>), such as Maintenance Kits on Robots. They lie in the In-tray of each building that keeps some
/// (<see cref="BuildingRecord.CareBatch"/>), where haulers bring them. A Unit that is there anyway, on a pad for one, gets its next when the last is half used up;
/// one whose last is used up goes there, as others go to a meal (<see cref="MealTrip"/>). What is left of the last one counts on, so it is one for each Unit and time.
/// </summary>
public sealed partial class Match
{
    /// <summary>What Units of <paramref name="side"/> want used on them now; null for nothing.</summary>
    internal NeedRecord? CareOf(SideId side) =>
        side != SideId.Neutral && Mode.People != null && FactionOf(side).NeedFor(NeedKind.Care) is NeedRecord need && IsNeedOn(side, need) ? need : null;

    /// <summary>What the In-tray of <paramref name="building"/> keeps for the Units of its Side, before anybody wants it too.</summary>
    private IEnumerable<GoodAmount> CareKeptAt(BuildingState building, int batches)
    {
        int batch = Definitions.GetBuilding(building.Definition).CareBatch;
        if (batch > 0 && Mode.People != null && FactionOf(building.Side).NeedFor(NeedKind.Care) is NeedRecord need)
        {
            foreach (GoodAmount choice in need.Choices)
            {
                yield return choice with { Amount = choice.Amount * batch * batches };
            }
        }
    }

    private bool KeepsCare(BuildingState building) => Definitions.GetBuilding(building.Definition).CareBatch > 0 && Mode.People != null
        && building.Side != SideId.Neutral && FactionOf(building.Side).NeedFor(NeedKind.Care) != null;

    /// <summary>True for one that goes without for too long.</summary>
    private static bool LacksCare(UnitState unit, NeedRecord need) => unit.Hero == null && unit.TicksOfCare <= -TicksIn(need.GraceSeconds);

    /// <summary>How many Units of <paramref name="side"/> were looked after in time. Those that stand still aren't counted: they can't go anywhere for it.</summary>
    private NeedState CountCare(SideId side, NeedRecord need)
    {
        int all = 0;
        int without = 0;
        foreach (List<UnitState> units in new[] { _units, _unitsInside })
        {
            foreach (UnitState unit in units)
            {
                if (unit.Side == side && unit is { IsAlive: true, Hero: null, HasSeized: false })
                {
                    all++;
                    without += LacksCare(unit, need) ? 1 : 0;
                }
            }
        }

        return new NeedState(all - without, all);
    }

    /// <summary>For how long a new Unit has been looked after: half the time at least, and no two in a row are due together.</summary>
    private int FirstCareOf(UnitState unit)
    {
        int time = TicksIn(unit.Side == SideId.Neutral || Mode.People == null ? 0 : FactionOf(unit.Side).NeedFor(NeedKind.Care)?.Seconds ?? 0);
        return (time / 2) + (int)(((ulong)unchecked((uint)unit.Id.Value * 2654435769u) * (ulong)time) >> 32);
    }

    /// <summary>Says for how many more <paramref name="seconds"/> all Units of <paramref name="side"/> have been looked after, less than 0 for how long they have gone without: how a test or a screenshot stages it.</summary>
    public void StageCare(SideId side, int seconds)
    {
        foreach (UnitState unit in _units)
        {
            unit.TicksOfCare = unit.Side == side ? seconds * TickRate.TicksPerSecond : unit.TicksOfCare;
        }
    }

    /// <summary>Counts down for everybody, and lets those look whose turn it is.</summary>
    private void TickCare()
    {
        foreach (SideId side in Mode.People == null ? [] : _sides)
        {
            if (CareOf(side) is not NeedRecord need)
            {
                continue;
            }

            int look = SimMath.Max(1, TicksIn(Mode.People!.LookSeconds));
            int early = TicksIn(need.Seconds) * need.EarlyPercent / 100;

            // Whoever sets off changes the lists.
            List<UnitState> due = [];
            int all = 0;
            int away = 0;
            foreach (List<UnitState> units in new[] { _units, _unitsInside })
            {
                foreach (UnitState unit in units)
                {
                    if (unit.Side != side || unit is not { IsAlive: true, Hero: null })
                    {
                        continue;
                    }

                    all++;
                    away += unit.Meal != null ? 1 : 0;
                    unit.TicksOfCare--;
                    if (unit.TicksOfCare <= early && unit.Meal == null && !unit.IsFlat && (_tick + unit.Id.Value) % look == 0)
                    {
                        due.Add(unit);
                    }
                }
            }

            int most = SimMath.Max(1, (int)(all * Mode.People!.AtTableShare));
            foreach (UnitState unit in due)
            {
                away += LookForCare(unit, need, mayLeave: away < most) ? 1 : 0;
            }
        }
    }

    /// <summary><paramref name="unit"/> could do with care: it gets it where it is, or sets off once it is due; true when it did that. Nobody sets off while the bell or a Storm is on.</summary>
    private bool LookForCare(UnitState unit, NeedRecord need, bool mayLeave)
    {
        bool HasPlace(BuildingState building) => building.IsOperational && HasCareFor(building, need) && CountComingForCare(building) < CareLeftAt(building, need);
        foreach (BuildingState building in _buildings)
        {
            if (building.Side != unit.Side || !building.IsOperational || !HasCareFor(building, need))
            {
                continue;
            }

            if (unit.Inside == building.Id || unit.Battery is { Phase: ChargePhase.Charging } battery && battery.Station == building.Id || (unit.Inside.IsNone && IsAtBuilding(unit, building)))
            {
                UseCareOn(unit, building, need);
                return false;
            }
        }

        if (!mayLeave || unit.TicksOfCare > 0 || IsBellOn(unit.Side) || IsStormOn || NearestBuilding(unit, HasPlace, withWay: false, out _, out _) is not BuildingState nearest)
        {
            return false;
        }

        if (!unit.Inside.IsNone)
        {
            return CanLeaveCrew(unit) && LeaveCrewFor(unit, nearest, isForCare: true);
        }

        if (!(CanLeaveWork(unit) || IsFighterAtRest(unit)))
        {
            return false;
        }

        if (_fleet is Carts.CartFleet fleet && fleet.CartOf(unit.Id) is CartState cart)
        {
            ReleasePuller(fleet, cart);
        }

        if (NearestBuilding(unit, HasPlace, withWay: true, out System.Numerics.Vector3 point, out System.Numerics.Vector3[]? path) is not BuildingState keeper)
        {
            return false;
        }

        bool hasWork = unit.IsWorking || IsHauler(unit.Id) || HasRoadJob(unit.Id);
        PutWorkDown(unit);
        unit.Meal = new MealTrip(keeper.Id) { IsForCare = true, Back = hasWork ? null : unit.Position };
        WalkPlanned(unit, point, path);
        return true;
    }

    /// <summary>True for a fighter that stands about with nothing to do.</summary>
    private bool IsFighterAtRest(UnitState unit) => unit is { Gathering: null, Weapon: not null, Muster: null, Hurt: null } && IsUnitIdle(unit.Id) && !unit.Mover.IsMoving && !IsAwayForItself(unit);

    private bool HasCareFor(BuildingState building, NeedRecord need) => CareLeftAt(building, need) > 0;

    /// <summary>For how many Units there is something in the In-tray of <paramref name="building"/> now.</summary>
    private int CareLeftAt(BuildingState building, NeedRecord need)
    {
        if (!KeepsCare(building) || _stores?.At(building.Id)?.InTray is not GoodsStore tray)
        {
            return 0;
        }

        int left = 0;
        foreach (GoodAmount choice in need.Choices)
        {
            left += tray.Usable(_stores.IndexOf(choice.Good)) / choice.Amount;
        }

        return left;
    }

    private int CountComingForCare(BuildingState building)
    {
        int coming = 0;
        foreach (UnitState unit in _units)
        {
            coming += unit.Meal is { IsForCare: true } trip && trip.At == building.Id && unit.IsAlive ? 1 : 0;
        }

        return coming;
    }

    /// <summary>Uses the best there is at <paramref name="building"/> on <paramref name="unit"/>. What it had left counts on, and one that came late is due again a little sooner.</summary>
    private void UseCareOn(UnitState unit, BuildingState building, NeedRecord need)
    {
        foreach (GoodAmount choice in need.Choices)
        {
            if (_stores!.At(building.Id)!.InTray!.Usable(_stores.IndexOf(choice.Good)) < choice.Amount)
            {
                continue;
            }

            for (int i = 0; i < choice.Amount; i++)
            {
                _stores.TryUse(building.Id, choice.Good, GoodsFlow.UsedOnUnits);
            }

            unit.TicksOfCare = TicksIn(need.Seconds) + SimMath.Max(unit.TicksOfCare, -TicksIn(need.GraceSeconds));
            return;
        }
    }

    /// <summary>For how long each Unit is looked after, and who has seized, in entity-id order. Nothing at all in a mode without people.</summary>
    private void WalkCare(IStateWalker walker)
    {
        if (Mode.People == null)
        {
            return;
        }

        foreach (List<UnitState> units in new[] { _units, _unitsInside })
        {
            foreach (UnitState unit in units)
            {
                int ticks = unit.TicksOfCare;
                bool hasSeized = unit.HasSeized;
                walker.Walk(ref ticks);
                walker.Walk(ref hasSeized);
                (unit.TicksOfCare, unit.HasSeized) = (ticks, hasSeized);
            }
        }
    }
}
