using System.Collections.Generic;
using NexusClash.Simulation.Buildings;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Production;
using NexusClash.Simulation.Units;

namespace NexusClash.Simulation.Matches;

/// <summary>
/// Housing and arrivals: the Unit cap a Side's Housing gives it, and the Units its buildings bring for
/// free, in each building's slot of the Side phase. No Good and no cap slot is taken beforehand: the
/// first building due takes the last place, and the others wait.
/// </summary>
public sealed partial class Match
{
    private (SideId Side, Newcomers Found)? _newcomers;
    private bool _countsOnce;

    /// <summary>The half places left under the Unit cap, whether they come as far as food goes, and how fast people come: 0 when nobody does.</summary>
    internal readonly record struct Newcomers(int FreeHalfPlaces, bool HasFood, float Speed);

    /// <summary>Ends the time in which <see cref="NewcomersOf"/> counts everybody once.</summary>
    internal readonly ref struct CountScope(Match match)
    {
        public void Dispose() => (match._countsOnce, match._newcomers) = (false, null);
    }

    private readonly record struct NewcomerMark(int Units, int Inside, bool IsAlive, bool IsSite, bool IsOperational, bool IsClosed, UpgradeKind Upgrade, bool Builds);

    /// <summary>
    /// The most Units <paramref name="side"/> may have now: the Housing of its finished buildings added
    /// up, at most its Faction's <see cref="FactionRecord.UnitCap"/>, or that of its Tier in a Match mode with those. A Faction without Housing has that cap always.
    /// </summary>
    public int UnitCapOf(SideId side)
    {
        FactionRecord faction = FactionOf(side);
        int most = HighestUnitCapOf(side);
        if (!Definitions.HasHousing(faction))
        {
            return most;
        }

        return SimMath.Min(BedsOf(side), most);
    }

    /// <summary>The Housing of <paramref name="side"/>'s finished buildings added up.</summary>
    private int BedsOf(SideId side)
    {
        int housing = 0;
        foreach (BuildingState building in _buildings)
        {
            if (building.Side == side && building.IsAlive && !building.IsUnderConstruction)
            {
                housing += HousingOf(building);
            }
        }

        return housing;
    }

    /// <summary>The highest cap <paramref name="side"/> can have now, with all the Housing in the world: that of its Faction, or of its Tier.</summary>
    internal int HighestUnitCapOf(SideId side) => TierOf(side)?.UnitCap ?? FactionOf(side).UnitCap;

    /// <summary>The highest cap <paramref name="side"/> can have as far as everyone knows: that of its Faction, or of the Tier it was last heard to reach.</summary>
    internal int HeardUnitCapOf(SideId side) => TierStateOf(side) is { } state ? RightsOf(side).Tiers[state.Heard].UnitCap : FactionOf(side).UnitCap;

    private void TickArrivals(BuildingState building)
    {
        if (building.Arrivals is not ArrivalState arrivals
            || !building.IsOperational
            || building.Conditions.WorkFactor <= 0f
            || Definitions.GetBuilding(building.Definition).Arrivals is not ArrivalRecord record
            || NewcomersOf(building.Side) is not { HasFood: true, Speed: > 0f and float speed } newcomers
            || newcomers.FreeHalfPlaces < Definitions.GetUnit(record.Unit).HalfPlaces)
        {
            return;
        }

        PayForArrival(building, arrivals, record);
        if (arrivals.Advance(TickRate.TickSeconds * CrankFactorOf(building) * speed, record.Seconds))
        {
            if (!TryArriveAtHero(building, record.Unit))
            {
                SpawnBeside(building, record.Unit);
            }
        }
    }

    /// <summary>
    /// Has <see cref="NewcomersOf"/> count everybody once for all homes of a Side, for as long as the scope lasts. Nothing may change meanwhile but what
    /// <see cref="ForgetNewcomers"/> is told of.
    /// </summary>
    internal CountScope CountNewcomersOnce()
    {
        (_countsOnce, _newcomers) = (true, null);
        return new CountScope(this);
    }

    /// <summary>What <paramref name="side"/> has for newcomers now.</summary>
    internal Newcomers NewcomersOf(SideId side)
    {
        if (_newcomers is (SideId of, Newcomers known) && of == side)
        {
            return known;
        }

        Newcomers found = new((UnitCapOf(side) * UnitRecord.WholePlace) - HalfPlacesUsedBy(side), HasFoodForNewcomers(side), ArrivalSpeedOf(side));
        if (_countsOnce)
        {
            _newcomers = (side, found);
        }

        return found;
    }

    /// <summary>What of the match and <paramref name="building"/> changes <see cref="NewcomersOf"/> while that building ticks: who is there, how many have a bed, what is being built.</summary>
    private NewcomerMark MarkOf(BuildingState building) =>
        new(_units.Count, _unitsInside.Count, building.IsAlive, building.IsUnderConstruction, building.IsOperational, building.Works.IsClosed, building.Works.Upgrade, building.ProductionBuilding?.HasActiveBuild == true);

    private void ForgetNewcomers(BuildingState building, NewcomerMark before)
    {
        if (_newcomers != null && MarkOf(building) != before)
        {
            _newcomers = null;
        }
    }

    /// <summary>
    /// How fast newcomers come to <paramref name="side"/>, as its mood has it. A Side with fewer Workers than a match begins with gets some at the usual speed however
    /// low its mood is: with too few to stock a shelf or grant a wish it could never lift that again.
    /// </summary>
    private float ArrivalSpeedOf(SideId side)
    {
        if (MoodStepOf(side) is not MoodStepRecord step)
        {
            return 1f;
        }

        return step.ArrivalSpeed <= 0f && CountWorkers(side) < SimMath.Max(1, Mode.OpeningWorkers) ? FactionOf(side).Mood![MoodStep.Normal].ArrivalSpeed : step.ArrivalSpeed;
    }

    /// <summary>Nobody comes to an empty table but to a Side with next to no Workers left, or it could never fill that again.</summary>
    private bool HasFoodForNewcomers(SideId side) => HasFood(side) || CountWorkers(side) < Mode.People!.WorkersWithoutMeal;

    private int CountWorkers(SideId side)
    {
        int count = 0;
        foreach (List<UnitState> units in new[] { _units, _unitsInside })
        {
            foreach (UnitState unit in units)
            {
                count += unit.Side == side && unit is { IsAlive: true, Gathering: not null, Hero: null } ? 1 : 0;
            }
        }

        return count;
    }
}
