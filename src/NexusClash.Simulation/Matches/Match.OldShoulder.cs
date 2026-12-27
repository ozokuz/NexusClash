using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using NexusClash.Simulation.Buildings;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Events;
using NexusClash.Simulation.Events.Effects;
using NexusClash.Simulation.Glades;
using NexusClash.Simulation.Units;

namespace NexusClash.Simulation.Matches;

/// <summary>The Old Shoulder: a giant that sleeps lighter with everything one takes off it, and once it is up walks straight ahead over whatever is there.</summary>
public sealed partial class Match
{
    private const int Awake = 1000;

    /// <summary>How fast a giant walks, in metres a second, and how far beside its way its feet come down.</summary>
    private const float GiantSpeed = 1.6f;
    private const float GiantReach = 1.8f;

    private readonly List<Sleeper> _sleepers = [];
    private readonly List<GiantWalk> _giants = [];

    internal IReadOnlyList<GiantWalk> Giants => _giants;

    /// <summary>How near to waking what sleeps in <paramref name="glade"/> is, in thousandths; null when nothing sleeps there.</summary>
    internal int? UnrestIn(GladeState glade)
    {
        if (!glade.HasCentre || ContentOf(glade).AllEffects.OfType<StirSleeper>().FirstOrDefault() is not StirSleeper stir)
        {
            return null;
        }

        Sleeper sleeper = _sleepers.Find(each => each.Glade == glade.Id);
        return (int)SimMath.Max(0L, sleeper.Unrest - ((_tick - sleeper.At) * stir.QuietPerMinute / (60L * TickRate.TicksPerSecond)));
    }

    /// <summary>For tests: so near to waking is what sleeps in <paramref name="glade"/> now.</summary>
    internal void StageUnrest(GladeState glade, int unrest)
    {
        _sleepers.RemoveAll(each => each.Glade == glade.Id);
        _sleepers.Add(new Sleeper(glade.Id, unrest, _tick));
    }

    /// <summary>Where a giant that lies in <paramref name="glade"/> looks. Nobody chose that, and it never changes.</summary>
    internal static Vector3 LookOf(GladeState glade) => Direction(glade.Id.Value * CrateTurn);

    void IEventHost.StirSleeper(ContestResult result, StirSleeper stir)
    {
        if (result.Glade is not GladeState glade || UnrestIn(glade) is not int unrest)
        {
            return;
        }

        _sleepers.RemoveAll(each => each.Glade == glade.Id);
        unrest += stir.PerMille;
        if (unrest < Awake)
        {
            _sleepers.Add(new Sleeper(glade.Id, unrest, _tick));
            return;
        }

        foreach (EventEffect effect in stir.Woken)
        {
            effect.Apply(this, result);
        }

        EndGlade(glade);
    }

    void IEventHost.SendGiant(ContestResult result, bool isTurned, int damage, int warnSeconds)
    {
        if (result.Glade is not GladeState glade)
        {
            return;
        }

        ((IEventHost)this).ClearMiddle(result);
        Vector3 way = LookOf(glade);
        if (isTurned && SidesOf(result, Whose.WinnersRival).Select(side => (SideId?)side).FirstOrDefault() is SideId rival)
        {
            Vector3 toRival = HqPlaceOf(rival) - glade.Position;
            toRival.Y = 0f;
            way = Vector3.Normalize(toRival);
        }

        _giants.Add(new GiantWalk(glade.Position, way, _tick + TicksOf(warnSeconds), damage));
        TellEverybody(ForbiddenNewsKind.GiantAwake, result.Winners.FirstOrDefault(SideId.Neutral), glade, amount: warnSeconds);
    }

    private void TickGiants()
    {
        for (int i = _giants.Count - 1; i >= 0; i--)
        {
            GiantWalk giant = _giants[i];
            if (_tick < giant.SetsOffAt)
            {
                continue;
            }

            giant = giant with { Position = giant.Position + (giant.Way * (GiantSpeed / TickRate.TicksPerSecond)) };
            _giants[i] = giant;
            if (SimMath.Abs(giant.Position.X) > EdgeOfMap.X || SimMath.Abs(giant.Position.Z) > EdgeOfMap.Y)
            {
                _giants.RemoveAt(i);
            }
            else if (_tick % (TickRate.TicksPerSecond / 2) == 0)
            {
                Trample(giant);
            }
        }
    }

    /// <summary>Where somebody who walks from <paramref name="from"/> along <paramref name="way"/> leaves the Map.</summary>
    internal Vector3 EndOfWay(Vector3 from, Vector3 way)
    {
        float toSide = way.X == 0f ? float.MaxValue : ((way.X > 0f ? EdgeOfMap.X : -EdgeOfMap.X) - from.X) / way.X;
        float toEnd = way.Z == 0f ? float.MaxValue : ((way.Z > 0f ? EdgeOfMap.Y : -EdgeOfMap.Y) - from.Z) / way.Z;
        return from + (way * SimMath.Max(0f, SimMath.Min(toSide, toEnd)));
    }

    private Vector2 EdgeOfMap => (Map?.Size ?? Settings.MapSize) * 0.5f;

    /// <summary>Hits <paramref name="building"/> with what comes out of a Glade: that lays an HQ low at 1 HP at worst, and never decides a match by itself.</summary>
    private void DealDamageButSpareHq(BuildingState building, int damage) => DealDamage(building.Id, IsHq(building) ? SimMath.Min(damage, building.Hp - 1) : damage, EntityId.None);

    /// <summary>Everything below its feet is hit, and Cover it walks through is gone for good. It never ends a match: an HQ is left standing, just.</summary>
    private void Trample(GiantWalk giant)
    {
        int damage = giant.Damage / 2;
        foreach (BuildingState building in _buildings.Where(building => building.IsAlive && building.Side != SideId.Neutral && DistanceToEdge(building, giant.Position) <= GiantReach).ToArray())
        {
            DealDamageButSpareHq(building, damage);
        }

        foreach (UnitState unit in _units.Where(unit => unit.CanBeHit && UnitEdgeDistance(unit, giant.Position) <= GiantReach).ToArray())
        {
            DealDamage(unit.Id, damage, EntityId.None);
        }

        foreach (GladeState glade in _glades)
        {
            float far = (glade.Screen.Cells * 0.5f * BuildGrid.CellSize * 1.5f) + GiantReach;
            if (glade.Gate.Count == 0 && SimMath.DistanceSquared(glade.Position, giant.Position) <= far * far)
            {
                BreakCover(glade, cell => SimMath.DistanceSquared(glade.Screen.CenterOf(cell), giant.Position) <= GiantReach * GiantReach, SideId.Neutral);
            }
        }
    }
}
