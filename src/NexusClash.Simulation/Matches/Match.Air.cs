using System.Collections.Generic;
using System.Numerics;
using NexusClash.Simulation.Buildings;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Goods;
using NexusClash.Simulation.Movement;
using NexusClash.Simulation.Orders;
using NexusClash.Simulation.People;
using NexusClash.Simulation.Units;

namespace NexusClash.Simulation.Matches;

/// <summary>
/// Air in a world where people carry their own (<see cref="AirRecord"/>). A Unit that wants air has a tank, which empties outside and fills inside a building and in
/// the air around one (<see cref="CoverMap"/>). It turns back by itself while there is enough left for the way, fills up and takes its job up again, unless it was told to
/// go on. Nobody dies of it without a word: its Side hears when one won't get back in time, and again when its tank is empty, and only then does it lose HP.
/// </summary>
public sealed partial class Match
{
    /// <summary>How many Units look for the way back in one tick.</summary>
    private const int AirLooksPerTick = 4;

    /// <summary>How near its place, in metres, somebody who turned back counts as still there.</summary>
    private const float NoWayAtAll = 6f;

    private readonly List<(float Metres, float Reach, BuildingState Building)> _airSources = [];

    /// <summary>How many Units may still look for a way back in this tick. Set anew before each one, so not walked.</summary>
    private int _airLooksLeft;

    /// <summary>A full tank for <paramref name="unit"/>; null for one that needs none here.</summary>
    private AirState? NewTankOf(UnitState unit) =>
        Environment.Air is AirRecord air && unit.Side != SideId.Neutral && FactionOf(unit.Side).NeedFor(NeedKind.Air) != null ? new AirState(air, unit.Position) : null;

    /// <summary>Leaves Unit <paramref name="id"/> air for so many more seconds: staging and tests.</summary>
    public void StageAir(EntityId id, float seconds)
    {
        if (_unitsById.TryGetValue(id, out UnitState? unit) && unit.Air is AirState air)
        {
            air.Left = (int)(seconds * TickRate.TicksPerSecond);
        }
    }

    /// <summary>True where <paramref name="side"/>'s people can breathe; everywhere in a world with air.</summary>
    internal bool HasAirAt(Vector3 place, SideId side) => Environment.Air is not AirRecord air || IsCovered(air.Kind, place, side);

    /// <summary>True where <paramref name="unit"/> can breathe: in the air of its Team, and of whoever lets it through for a deal or as a guest.</summary>
    private bool HasAirFor(UnitState unit, Vector3 place)
    {
        if (HasAirAt(place, unit.Side))
        {
            return true;
        }

        for (int i = 0; HasDealings && i < _sides.Count; i++)
        {
            if (!AreAllies(unit.Side, _sides[i]) && HasSafePassage(unit, _sides[i]) && HasAirAt(place, _sides[i]))
            {
                return true;
            }
        }

        return false;
    }

    private static void FillTank(UnitState unit)
    {
        if (unit.Air is AirState air)
        {
            air.Left = air.Full;
            air.Breathe(unit.Position);
            air.Leave();
        }
    }

    /// <summary>One tick of the tank of <paramref name="unit"/>, whatever it does.</summary>
    private void TickAir(UnitState unit)
    {
        if (unit.Air is not AirState air)
        {
            return;
        }

        if (!air.Served.IsNone && !air.IsAway && unit is { Refuge: null, Protest: null, Hurt: null })
        {
            // Whoever put it down for the bell or a bed as well has it served again already.
            EntityId served = air.Served;
            air.Served = EntityId.None;
            Serve(unit, served);
        }

        AirRecord rules = Environment.Air!;
        if (HasAirFor(unit, unit.Position))
        {
            air.Left += SimMath.Max(1, air.Full / SimMath.Max(1, TicksIn(rules.FillSeconds)));
            air.Breathe(unit.Position);
            return;
        }

        NoteWayBack(unit, air);
        air.Left--;
        if (!air.IsEmpty)
        {
            return;
        }

        if (air.EmptyTicks == 0)
        {
            _tickEvents.Add(new OutOfAir(_tick, unit.Side, unit.Position, unit.Id));
        }

        air.EmptyTicks++;
        if (air.EmptyTicks % TickRate.TicksPerSecond == 0)
        {
            DealDamage(unit.Id, SimMath.Max(1, (int)((long)unit.MaxHp * rules.HarmPerMinute / 6000L)), EntityId.None);
        }
    }

    /// <summary>
    /// Keeps how far <paramref name="unit"/> is from air. That counts only for as long as there is air where it leads to: when a post ran dry or
    /// somebody broke it, all that is known is that it is farther.
    /// </summary>
    private void NoteWayBack(UnitState unit, AirState air)
    {
        if (air.WayBack == 0f)
        {
            air.Near = HasAirFor(unit, air.From) ? NearestAirTo(unit) : EntityId.None;
            air.WayBack = air.Near.IsNone ? AirState.Unknown : air.WayBack;
        }
        else if (!air.Near.IsNone && (_tick + unit.Id.Value) % TickRate.TicksPerSecond == 0 && !GivesAirTo(unit, air.Near))
        {
            (air.Near, air.WayBack) = (EntityId.None, AirState.Unknown);
        }

        air.WayBack += UnitMover.FlatDistance(air.From, unit.Position);
        air.From = unit.Position;
    }

    private bool GivesAirTo(UnitState unit, EntityId source) => _buildingsById.TryGetValue(source, out BuildingState? building) && AirReachFor(unit, building) > 0f;

    /// <summary>The building whose air begins nearest to <paramref name="unit"/>, whatever the way; none without any.</summary>
    private EntityId NearestAirTo(UnitState unit)
    {
        EntityId nearest = EntityId.None;
        float closest = float.PositiveInfinity;
        foreach (BuildingState building in _buildings)
        {
            if (AirReachFor(unit, building) is > 0f and float reach && DistanceToEdge(building, unit.Position) - reach is float metres && metres < closest)
            {
                (nearest, closest) = (building.Id, metres);
            }
        }

        return nearest;
    }

    /// <summary><paramref name="unit"/> found the way to the air of <paramref name="source"/>.</summary>
    private static void Learn(AirState air, BuildingState source, float metres) => (air.Near, air.WayBack) = (source.Id, SimMath.Max(BuildGrid.CellSize, metres));

    /// <summary>One tick of a Unit with a tank that is free to act: it goes back in time, and stays where it can breathe until it is full.</summary>
    private void TickWayBack(UnitState unit)
    {
        if (unit.Air is not AirState air)
        {
            return;
        }

        switch (air.Phase)
        {
            case AirPhase.None:
                LookAfterAir(unit, air);
                break;
            case AirPhase.GoingBack:
                TickGoingBack(unit, air);
                break;
            case AirPhase.Filling when air.Left >= air.Full:
                air.Leave();
                break;
            case AirPhase.Filling when !HasAirFor(unit, unit.Position):
                air.Phase = AirPhase.GoingBack;
                break;
        }
    }

    private void LookAfterAir(UnitState unit, AirState air)
    {
        if (air.GoesOn)
        {
            // Only until its job is done, or it has another.
            bool isIdle = IsUnitIdle(unit.Id);
            air.Holds = air.Holds && isIdle && !HasAirFor(unit, unit.Position);
            air.GoesOn = !isIdle || air.Holds;
            WarnWhoGoesOn(unit, air);
            return;
        }

        int spare = Environment.Air!.SpareSeconds;
        if (HasAirFor(unit, unit.Position) || air.SecondsLeft > SecondsToWalk(unit, air.WayBack) + spare || HeadsForAir(unit, air)
            || (air.Trouble != AirTrouble.None && (_tick + unit.Id.Value) % TickRate.TicksPerSecond != 0) || _airLooksLeft <= 0)
        {
            return;
        }

        _airLooksLeft--;
        AirTrouble trouble = FindAir(unit, out BuildingState? source, out Vector3 point, out Vector3[]? path, out float metres);
        if (source == null)
        {
            Report(unit, air, trouble);
            return;
        }

        // It knew only how far it had come. The way may be shorter than that, and then there is time left.
        Learn(air, source, metres);
        float seconds = SecondsToWalk(unit, metres);
        if (air.SecondsLeft > seconds + spare + 1f)
        {
            Report(unit, air, AirTrouble.None);
            return;
        }

        bool isTooFar = HasCurrentOrder(unit) && ((2f * seconds) + spare) * 100f >= Environment.Air.TankSeconds * Environment.Air.TooFarPercent;
        Report(unit, air, seconds > air.SecondsLeft ? AirTrouble.TooLate : isTooFar ? AirTrouble.JobTooFar : AirTrouble.None);
        if (_fleet?.CartOf(unit.Id) is { IsHarnessed: true, IsOnRoad: true } cart)
        {
            // The Cart waits beside the road for the next one.
            PullOver(_fleet, cart);
        }

        RememberJob(unit, comesBack: unit.Gathering == null && !isTooFar);
        if (isTooFar)
        {
            unit.Queue.Clear();
        }

        air.Phase = AirPhase.GoingBack;
        air.Source = source.Id;
        unit.RepathCooldown = 0f;
        WalkPlanned(unit, point, path);
    }

    /// <summary>The Side of <paramref name="unit"/>, which was told to go on, hears when it won't get back in time any more: that is its first warning, the empty tank the second.</summary>
    private void WarnWhoGoesOn(UnitState unit, AirState air)
    {
        if (!air.GoesOn || air.Trouble is AirTrouble.TooLate or AirTrouble.NoSource or AirTrouble.NoWay || _airLooksLeft <= 0
            || HasAirFor(unit, unit.Position) || air.SecondsLeft > SecondsToWalk(unit, air.WayBack))
        {
            return;
        }

        _airLooksLeft--;
        AirTrouble trouble = FindAir(unit, out BuildingState? source, out _, out _, out float metres);
        if (source == null)
        {
            Report(unit, air, trouble);
            return;
        }

        Learn(air, source, metres);
        if (air.SecondsLeft < SecondsToWalk(unit, metres))
        {
            Report(unit, air, AirTrouble.TooLate);
        }
    }

    private void TickGoingBack(UnitState unit, AirState air)
    {
        if (HasAirFor(unit, unit.Position))
        {
            air.Phase = AirPhase.Filling;
            air.Source = EntityId.None;
            unit.Mover.Stop(this);
            return;
        }

        if (_buildingsById.TryGetValue(air.Source, out BuildingState? source) && AirReachFor(unit, source) > 0f)
        {
            if (!TryKeepWalkingTo(unit, source))
            {
                air.Leave();
                Report(unit, air, AirTrouble.NoWay);
            }

            return;
        }

        // Somebody broke it, or it ran out: the next one, if there is any.
        if (_airLooksLeft <= 0)
        {
            return;
        }

        _airLooksLeft--;
        AirTrouble trouble = FindAir(unit, out BuildingState? other, out Vector3 point, out Vector3[]? path, out float metres);
        if (other == null)
        {
            air.Leave();
            unit.Mover.Stop(this);
            Report(unit, air, trouble);
            return;
        }

        Learn(air, other, metres);
        air.Source = other.Id;
        Report(unit, air, SecondsToWalk(unit, metres) > air.SecondsLeft ? AirTrouble.TooLate : air.Trouble);
        unit.RepathCooldown = 0f;
        WalkPlanned(unit, point, path);
    }

    /// <summary>Notes what is wrong with the way back of <paramref name="unit"/>. Its Side hears of it once.</summary>
    private void Report(UnitState unit, AirState air, AirTrouble trouble)
    {
        if (trouble != AirTrouble.None && trouble != air.Trouble)
        {
            _tickEvents.Add(new AirLow(_tick, unit.Side, unit.Position, unit.Id, trouble));
        }

        air.Trouble = trouble;
    }

    private float SecondsToWalk(UnitState unit, float metres) => metres / SimMath.Max(0.1f, unit.Speed * OffRoadPaceOf(unit) * WalkShareOf(unit));

    /// <summary>True for one that is on its way to somewhere it can breathe, or into a building, and gets there before its tank is empty: it needn't turn round for air.</summary>
    private bool HeadsForAir(UnitState unit, AirState air)
    {
        if (!unit.Mover.IsMoving || !(!unit.Crewing.IsNone || unit.Refuge is { Building.IsNone: false } || IsOnWayToBed(unit) || HasAirFor(unit, unit.Mover.Destination)))
        {
            return false;
        }

        float metres = 0f;
        Vector3 from = unit.Position;
        foreach (Vector3 corner in unit.Mover.RemainingPath)
        {
            metres += UnitMover.FlatDistance(from, corner);
            from = corner;
        }

        return SecondsToWalk(unit, metres) + 1f <= air.SecondsLeft;
    }

    /// <summary>How far from its edge <paramref name="building"/> gives <paramref name="side"/>'s people air now, in metres; 0 when it gives none, or not enough by itself.</summary>
    private float AirReachOf(BuildingState building, SideId side)
    {
        float reach = 0f;
        if (!building.IsAlive || building.IsUnderConstruction)
        {
            return reach;
        }

        foreach (CoverRecord cover in Definitions.GetBuilding(building.Definition).Covers)
        {
            if (cover.Kind == Environment.Air!.Kind && cover.Share >= Simulation.Cover.CoverMap.Full && (!cover.IsForTeam || TeamOf(building.Side) == TeamOf(side)) && (!cover.NeedsWork || GivesCoverByWork(building)))
            {
                reach = SimMath.Max(reach, cover.Reach);
            }
        }

        return reach;
    }

    /// <summary><see cref="AirReachOf"/> for one Unit, which may also breathe where another Side lets it through.</summary>
    private float AirReachFor(UnitState unit, BuildingState building) =>
        AirReachOf(building, !AreAllies(unit.Side, building.Side) && HasSafePassage(unit, building.Side) ? building.Side : unit.Side);

    /// <summary>Where <paramref name="unit"/> is back in air soonest, and how far it is there, to the edge of that air.</summary>
    private AirTrouble FindAir(UnitState unit, out BuildingState? source, out Vector3 point, out Vector3[]? path, out float metres)
    {
        (source, point, path, metres) = (null, unit.Position, null, float.MaxValue);
        _airSources.Clear();
        foreach (BuildingState building in _buildings)
        {
            if (AirReachFor(unit, building) is > 0f and float reach)
            {
                // It gives none to higher ground, so from up there all of the way counts.
                reach = GroundHeightAt(unit.Position) > GroundHeightAt(building.Position) + 1f ? 0f : reach;
                _airSources.Add((SimMath.Max(0f, DistanceToEdge(building, unit.Position) - reach), reach, building));
            }
        }

        if (_airSources.Count == 0)
        {
            return AirTrouble.NoSource;
        }

        _airSources.Sort(static (a, b) => a.Metres != b.Metres ? a.Metres.CompareTo(b.Metres) : a.Building.Id.CompareTo(b.Building.Id));
        for (int i = 0; i < _airSources.Count && i < Environment.Air!.SourcesTried && _airSources[i].Metres < metres; i++)
        {
            (_, float reach, BuildingState building) = _airSources[i];
            if (!TryPlanWalkTo(unit, building, out Vector3 to, out Vector3[]? way))
            {
                continue;
            }

            // The air ends at a cell, so it may begin a little later than its reach says.
            float length = way == null ? 0f : SimMath.Max(0f, PathLength(unit.Position, way) - reach + (2f * BuildGrid.CellSize));
            if (length < metres)
            {
                (source, point, path, metres) = (building, to, way, length);
            }
        }

        return source == null ? AirTrouble.NoWay : AirTrouble.None;
    }

    /// <summary><paramref name="unit"/> no longer goes back, or stays, for air.</summary>
    private void StopGettingAir(UnitState unit)
    {
        if (unit.Air is { IsAway: true } air)
        {
            air.Leave();
            unit.Mover.Stop(this);
        }
    }

    /// <summary>Whatever is left in its tank, <paramref name="unit"/> goes on with what it does, or did before it turned back, until that is done.</summary>
    private OrderRejection GoOn(UnitState unit, AirState air)
    {
        StopGettingAir(unit);
        if (unit.Queue is { Count: 1 } && unit.Queue.Entries[0] is { Kind: UnitOrderKind.Move } back && UnitMover.FlatDistance(back.Point, unit.Position) < NoWayAtAll)
        {
            // All it had to do was to stand there.
            unit.Queue.Clear();
        }

        (air.GoesOn, air.Holds) = (true, IsUnitIdle(unit.Id));
        return OrderRejection.None;
    }

    /// <summary>For how many Units of <paramref name="side"/> with a tank all is well with their air.</summary>
    private NeedState CountAir(SideId side)
    {
        int all = 0;
        int without = 0;
        foreach (List<UnitState> units in new[] { _units, _unitsInside })
        {
            foreach (UnitState unit in units)
            {
                if (unit.Side == side && unit.IsAlive && unit.Air is AirState air)
                {
                    all++;
                    without += air.Trouble is AirTrouble.NoSource or AirTrouble.NoWay or AirTrouble.TooLate ? 1 : 0;
                }
            }
        }

        return new NeedState(all - without, all);
    }

    /// <summary>The tanks, in entity-id order, and what is left of the last Good in each building that makes air. Nothing at all in a world with air.</summary>
    private void WalkAir(IStateWalker walker)
    {
        if (Environment.Air == null)
        {
            return;
        }

        foreach (List<UnitState> units in new[] { _units, _unitsInside })
        {
            foreach (UnitState unit in units)
            {
                if (walker.IsReading)
                {
                    // Whether it has one follows from whose it is.
                    unit.Air = NewTankOf(unit);
                }

                unit.Air?.Walk(walker);
            }
        }

        foreach (BuildingState building in _buildings)
        {
            if (Definitions.GetBuilding(building.Definition).AirSupply != null)
            {
                int ticks = building.AirTicks;
                walker.Walk(ref ticks);
                building.AirTicks = ticks;
            }
        }
    }
}
