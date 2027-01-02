using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using NexusClash.Simulation.Buildings;
using NexusClash.Simulation.Combat;
using NexusClash.Simulation.Matches;
using NexusClash.Simulation.Orders;
using NexusClash.Simulation.Units;

namespace NexusClash.Simulation.Bot;

/// <summary>
/// Fighters with batteries. By itself one goes to charge only once its battery is low, which is too late far from home: it would stand flat before the enemy HQ for the rest of the
/// match. So the Bot sends it home while it still gets there, and fills up those who wait for the next wave.
/// </summary>
internal sealed partial class BotCombatDirector
{
    /// <summary>How long a flat robot is left alone once somebody was sent to it: whoever can't get there would be sent again every tick.</summary>
    private const int WakeRestSeconds = 20;

    private readonly Dictionary<EntityId, long> _nextWake = [];

    /// <summary>How many times the straight way home a battery has to last: no way is straight, and fights and bad ground cost time.</summary>
    private const float WaysHomeLeft = 2.5f;

    /// <summary>A fighter that waits is charged when it has less than this, however near the enemy is, and never waits for more than <see cref="MostToLeave"/>.</summary>
    private const float LeastToLeave = 0.5f;
    private const float MostToLeave = 0.9f;

    /// <summary>True when the battery of <paramref name="unit"/>, if it has one, lasts for a wave: to the enemy HQ and home again.</summary>
    private static bool IsChargedForWave(BotWorld w, UnitState unit, BuildingState ownHq)
    {
        if (w.Match.Mode.Batteries == null || unit.Battery is not BatteryState battery)
        {
            return true;
        }

        float way = w.FindNearestEnemyHq() is BuildingState enemyHq ? SecondsTo(w, unit, enemyHq.Position, ownHq.Position) : 0f;
        float whole = battery.Full * battery.SecondsLeft / SimMath.Max(1, battery.Charge);
        return battery.SecondsLeft >= SimMath.Clamp(way * (1f + WaysHomeLeft), whole * LeastToLeave, whole * MostToLeave);
    }

    /// <summary>True for one that is to charge before it does anything else far from home.</summary>
    public static bool NeedsCharge(UnitState unit) => unit.Battery is BatteryState battery && battery.Charge < battery.Full * LeastToLeave;

    private void SendToCharge(BotWorld w, BuildingState ownHq, Vector3 home)
    {
        if (w.Match.Mode.Batteries == null)
        {
            return;
        }

        float townSqr = w.Tuning.RegroupRadius * w.Tuning.RegroupRadius;
        foreach (UnitState unit in w.Units)
        {
            if (!unit.IsAlive || !w.IsFighter(unit) || unit.Battery is not BatteryState battery)
            {
                continue;
            }

            // One of a wave that came home for ammunition or from a Storm charges there too, and goes with the next.
            bool isHome = unit.Weapon is WeaponState weapon && !HasFoe(weapon) && (!_attackGroup.Contains(unit.Id) || BotWorld.HorizontalSqrDistance(unit.Position, home) <= townSqr);
            if ((isHome && !IsChargedForWave(w, unit, ownHq)) || battery.SecondsLeft < SecondsTo(w, unit, unit.Position, ownHq.Position) * WaysHomeLeft)
            {
                if (w.ForUnit(MatchOrderKind.GoCharge, unit.Id, EntityId.None).Applied)
                {
                    _attackGroup.Remove(unit.Id);
                }
            }
        }
    }

    /// <summary>Whoever has charge to spare and nothing better to do brings a flat one some of it, so that it can go to charge. Else it would lie there for good and take a place.</summary>
    private void WakeFlat(BotWorld w)
    {
        if (w.Match.Mode.Batteries == null || !HqThreat.IsNone)
        {
            return;
        }

        foreach (UnitState flat in w.Match.Units)
        {
            if (flat.Side != w.Side || !flat.IsAlive || !flat.IsFlat || w.Match.Tick < _nextWake.GetValueOrDefault(flat.Id) || flat.Battery is not BatteryState { Carrier.IsNone: true } || w.Units.Any(unit => w.Match.RobotErrandOf(unit.Id)?.Robot == flat.Id))
            {
                continue;
            }

            UnitState? nearest = null;
            foreach (UnitState unit in w.Units)
            {
                if (!unit.IsAlive || unit.Mover.IsMoving || unit.Weapon is not { Order: CombatOrder.Idle } weapon || HasFoe(weapon) || unit.Battery == null || _attackGroup.Contains(unit.Id) || w.Match.RobotErrandOf(unit.Id) != null
                    || NeedsCharge(unit))
                {
                    continue;
                }

                nearest = nearest == null || BotWorld.HorizontalSqrDistance(unit.Position, flat.Position) < BotWorld.HorizontalSqrDistance(nearest.Position, flat.Position) ? unit : nearest;
            }

            if (nearest != null)
            {
                _nextWake[flat.Id] = w.Match.Tick + (WakeRestSeconds * TickRate.TicksPerSecond);
                w.ForUnit(MatchOrderKind.GiveCharge, nearest.Id, flat.Id);
            }
        }
    }

    private static bool HasFoe(WeaponState weapon) => weapon.Target.IsLive;

    private static float SecondsTo(BotWorld w, UnitState unit, Vector3 from, Vector3 to) => BotWorld.HorizontalDistance(from, to) / SimMath.Max(0.1f, w.Match.PaceOf(unit));
}
