using System.Collections.Generic;
using System.Numerics;
using NexusClash.Simulation.Buildings;
using NexusClash.Simulation.Units;

namespace NexusClash.Simulation.Matches;

/// <summary>
/// Stepping off a Construction site (#54): a Side may place a building over its Team's Idle Units.
/// Placement sends each one standing on the footprint or its clearance ring to a free place clear
/// of both, by stepping aside's rules (#53), and refuses when one has nowhere to go. Afterwards an
/// Idle Unit of the site's Team found standing on the footprint is sent off again each tick; one
/// with an Order carries it out first. Animals make way for any Side, whatever they do. Workers make no progress while any Unit stands on it.
/// </summary>
public sealed partial class Match
{
    /// <summary>How far, in metres, past a footprint's edge a Unit's centre still counts as on it: float slack for the navmesh edge.</summary>
    private const float OnFootprintSlack = 0.01f;

    private readonly List<UnitState> _unitsToStepOff = new();
    private readonly List<StepOff> _stepOffs = new();
    private readonly List<Vector3> _stepOffClaims = new();

    /// <summary>
    /// Sorts the live Units <paramref name="side"/> sees on the footprint or within its clearance
    /// ring: false when one blocks the placement (an enemy, or a Unit that is not Idle), otherwise
    /// true with the Team's Idle Units there in <see cref="_unitsToStepOff"/>, in entity-id order.
    /// </summary>
    private bool SortUnitsOnSite(SideId side, SiteArea area)
    {
        _unitsToStepOff.Clear();
        foreach (UnitState unit in _units)
        {
            if (!unit.IsAlive || !KnowsWhere(side, unit) || area.DistanceTo(unit.Position) > unit.Radius + area.Padding)
            {
                continue;
            }

            if (AnimalOf(unit) == null && (!AreAllies(side, unit.Side) || !IsUnitIdle(unit.Id)))
            {
                return false;
            }

            _unitsToStepOff.Add(unit);
        }

        return true;
    }

    /// <summary>
    /// Finds every Unit in <see cref="_unitsToStepOff"/> a distinct free place clear of
    /// <paramref name="area"/>, as far as <paramref name="side"/> sees the Units around, into
    /// <see cref="_stepOffs"/>; false when one has none.
    /// </summary>
    private bool TryFindStepOffPlaces(SideId side, SiteArea area)
    {
        _stepOffs.Clear();
        _stepOffClaims.Clear();
        foreach (UnitState unit in _unitsToStepOff)
        {
            if (!TryFindStepAsidePlace(unit, _stepOffClaims, area, other => Fog.IsVisibleTo(side, other.Id), out Vector3 place, out Vector3[] path))
            {
                _stepOffs.Clear();
                return false;
            }

            _stepOffClaims.Add(place);
            _stepOffs.Add(new StepOff(unit, place, path));
        }

        return true;
    }

    /// <summary>Sends the Units <see cref="TryFindStepOffPlaces"/> found places for on their way, once the site stands.</summary>
    private void SendUnitsOffSite()
    {
        float stopping = Definitions.Rules.StepAsideStoppingDistance;
        foreach (StepOff stepOff in _stepOffs)
        {
            stepOff.Unit.Mover.StepAside(this, stepOff.Place, stepOff.Path, stopping);
            StayAside(stepOff.Unit, stepOff.Place);
        }

        _stepOffs.Clear();
    }

    /// <summary>
    /// In building then Unit entity-id order, sends every standing Idle Unit found on a live
    /// Construction site of its Team to a free place clear of the footprint and its ring; the places
    /// taken join the tick's step-aside claims. One with nowhere to go stays, and the Workers wait.
    /// </summary>
    private void StepOffConstructionSites()
    {
        foreach (BuildingState site in _buildings)
        {
            if (!site.IsAlive || !site.IsUnderConstruction || !site.IsSolid || site.WaitsForGround)
            {
                continue;
            }

            var area = SiteArea.Of(site, Definitions.Rules.PlacementUnitClearancePadding);
            foreach (UnitState unit in _units)
            {
                if (unit.IsAlive && (AreAllies(site.Side, unit.Side) || AnimalOf(unit) != null) && IsOnFootprint(unit, area)
                    && (IsUnitIdle(unit.Id) || AnimalOf(unit) != null)
                    && TryFindStepAsidePlace(unit, _stepAsideClaims, area, null, out Vector3 place, out Vector3[] path))
                {
                    unit.Mover.StepAside(this, place, path, Definitions.Rules.StepAsideStoppingDistance);
                    StayAside(unit, place);
                    _stepAsideClaims.Add(place);
                }
            }
        }
    }

    /// <summary>True when a live Unit stands on <paramref name="site"/>'s footprint: its Workers wait.</summary>
    private bool AnyUnitOnFootprint(BuildingState site)
    {
        var area = SiteArea.Of(site, 0f);
        foreach (UnitState unit in _units)
        {
            if (unit.IsAlive && IsOnFootprint(unit, area))
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>
    /// True when <paramref name="unit"/>'s centre stands on the footprint, off the navmesh it cuts,
    /// or on its edge, where the navmesh holds one that left it partway. One beside it, its circle
    /// reaching over the edge, can still walk away and lets Workers build.
    /// </summary>
    private static bool IsOnFootprint(UnitState unit, SiteArea area) => area.DistanceTo(unit.Position) < OnFootprintSlack;

    /// <summary>A Unit sent off a site, the free place it goes to and the path there.</summary>
    private readonly record struct StepOff(UnitState Unit, Vector3 Place, Vector3[] Path);
}

/// <summary>A footprint on the ground plane, with the clearance ring round it a Unit keeps off: <see cref="Padding"/> metres past its edge.</summary>
internal readonly record struct SiteArea(Vector3 Center, float HalfX, float HalfZ, float Padding)
{
    public static SiteArea Of(BuildingState site, float padding) => new(site.Position, site.Footprint.X * 0.5f, site.Footprint.Y * 0.5f, padding);

    /// <summary>How far <paramref name="point"/> lies from the footprint's edge across the ground; 0 inside it.</summary>
    public float DistanceTo(Vector3 point)
    {
        float dx = SimMath.Max(SimMath.Abs(point.X - Center.X) - HalfX, 0f);
        float dz = SimMath.Max(SimMath.Abs(point.Z - Center.Z) - HalfZ, 0f);
        return SimMath.Length(new Vector2(dx, dz));
    }
}
