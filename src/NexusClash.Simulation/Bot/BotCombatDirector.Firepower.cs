using System.Numerics;
using NexusClash.Simulation.Buildings;
using NexusClash.Simulation.Combat;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Matches;
using NexusClash.Simulation.Orders;
using NexusClash.Simulation.Units;

namespace NexusClash.Simulation.Bot;

/// <summary>
/// Where Goods lie in stores, the Workers of an HQ mend it faster than a few fighters harm it, and the way back for ammunition is long. So a wave there goes as one: it waits until
/// what its fighters carry brings an HQ down, or until all are ready that can be, and one that comes home to Rearm goes with the next wave instead of walking back alone.
/// </summary>
internal sealed partial class BotCombatDirector
{
    /// <summary>How long an attack on an HQ counts: one that takes longer is lost to those who mend it.</summary>
    private const float AssaultSeconds = 30f;

    /// <summary>How much more than the HP of an HQ a wave brings: some shots go elsewhere, and its Workers mend it meanwhile.</summary>
    private const float SpareFirepower = 1.5f;

    /// <summary>An HQ that the wave brings down in so short a time comes before those who defend it.</summary>
    private const float FinishSeconds = 10f;

    private long _waveReadySince = -1;

    /// <summary>The fighter or Turret the wave fights now.</summary>
    private EntityId _threat;

    /// <summary>True while a wave that could go waits for more fighters; it never waits longer than a small wave does.</summary>
    private bool WaitsToGoAsOne(BotWorld w, bool isReady)
    {
        if (w.Match.Stores == null || !isReady || IsLastPush)
        {
            _waveReadySince = -1;
            return false;
        }

        _waveReadySince = _waveReadySince < 0 ? w.Match.Tick : _waveReadySince;
        if (SecondsSince(w, _waveReadySince) >= w.Tuning.FallbackWaitSeconds || w.FindNearestEnemyHq() is not BuildingState enemyHq)
        {
            return false;
        }

        float firepower = 0f;
        foreach (EntityId id in _readyAttackersBuffer)
        {
            firepower += w.Unit(id)?.Weapon is WeaponState weapon ? FirepowerOf(w, weapon, w.Unit(id)!) : 0f;
        }

        if (firepower >= enemyHq.MaxHp * SpareFirepower)
        {
            return false;
        }

        // Those that charge are not among the Side's Units here, and they come back soon.
        foreach (UnitState unit in w.Match.Units)
        {
            if (unit.Side == w.Side && unit is { IsAlive: true, IsFlat: false, Weapon: not null } && w.IsFighter(unit) && !StaysHome(w, unit)
                && !_reserveUnits.Contains(unit.Id) && !_readyAttackersBuffer.Contains(unit.Id))
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>True for one that has all its shots, or at least half where Goods lie in stores and there is nothing to fill the rest with: a colony short of one Good would else never attack.</summary>
    private static bool IsLoadedForWave(BotWorld w, UnitState unit) => w.IsFullyLoaded(unit.Id)
        || (w.Match.Stores != null && unit.Weapon is WeaponState weapon && 2 * weapon.Ammo >= weapon.MagazineCapacity && w.MagazineGoodOf(unit) is DefinitionId good && w.Stockpile[good] <= 0);

    /// <summary>
    /// True when the wave is to attack <paramref name="target"/> alone: a fighter or a Turret, or an HQ, which it picks only while neither is near. On an Attack-move it would stop at every
    /// Worker and hut on the way there, until its shots are gone or a Storm comes.
    /// </summary>
    private static bool GoesStraightFor(BotWorld w, EntityId target) => w.Match.Stores != null
        && (w.Unit(target) != null || (w.Building(target) is BuildingState building && (w.IsHq(building) || w.IsDefensive(building))));

    /// <summary>The enemy HQ when those of the wave who are near it bring it down before its defenders can stop them; null otherwise.</summary>
    private BuildingState? HqToFinish(BotWorld w, BuildingState? enemyHq)
    {
        if (w.Match.Stores == null || enemyHq == null || !w.Match.Fog.CanTarget(w.Side, enemyHq.Id))
        {
            return null;
        }

        return FirepowerBeside(w, enemyHq, FinishSeconds) >= enemyHq.Hp ? enemyHq : null;
    }

    /// <summary>The damage those of the wave who are near <paramref name="enemyHq"/> do to it in <paramref name="seconds"/>.</summary>
    private float FirepowerBeside(BotWorld w, BuildingState enemyHq, float seconds)
    {
        float firepower = 0f;
        foreach (EntityId id in _attackGroup)
        {
            firepower += w.Unit(id) is { IsAlive: true, Weapon: WeaponState weapon } unit && BotWorld.HorizontalDistance(unit.Position, enemyHq.Position) <= w.Tuning.LocalThreatRadius
                ? FirepowerOf(w, weapon, unit, seconds)
                : 0f;
        }

        return firepower;
    }

    /// <summary>The one the wave fights already, while it is in sight and near. Of two that are about as near it would else turn from one to the other and hit neither.</summary>
    private (EntityId, Vector3)? ThreatToGoOnWith(BotWorld w)
    {
        if (w.Match.Stores == null || _threat.IsNone)
        {
            return null;
        }

        Vector3? place = _visibleEnemyUnitsBuffer.Find(enemy => enemy.Id == _threat && enemy.PicksTargets)?.Position ?? _visibleEnemyBuildingsBuffer.Find(building => building.Id == _threat)?.Position;
        return place is Vector3 near && IsNearAnyAttacker(w, near, w.Tuning.LocalThreatRadius) ? (_threat, near) : null;
    }

    /// <summary>Takes those that came home to Rearm out of the wave.</summary>
    private void KeepRearmedHome(BotWorld w, Vector3 home)
    {
        if (w.Match.Stores == null || IsLastPush)
        {
            return;
        }

        float townSqr = w.Tuning.RegroupRadius * w.Tuning.RegroupRadius;
        for (int i = _attackGroup.Count - 1; i >= 0; i--)
        {
            EntityId id = _attackGroup[i];
            if (w.Unit(id) is { IsAlive: true, Weapon: WeaponState weapon } unit && BotWorld.IsRearming(weapon) && BotWorld.HorizontalSqrDistance(unit.Position, home) <= townSqr
                && w.ForUnit(MatchOrderKind.Rearm, id, EntityId.None).Applied)
            {
                _attackGroup.RemoveAt(i);
            }
        }
    }

    /// <summary>True for one that a Storm parted from its wave and that goes on alone with the Attack-move it had.</summary>
    private static bool IsLeftOfWave(BotWorld w, WeaponState weapon, Vector3 home) =>
        w.Match.Stores != null && weapon.Order == CombatOrder.AttackMoving && BotWorld.HorizontalDistance(weapon.AttackMovePoint, home) > w.Tuning.HqDefenseRadius;

    /// <summary>The damage <paramref name="weapon"/> does to an HQ in <paramref name="seconds"/> with the shots it has.</summary>
    private static float FirepowerOf(BotWorld w, WeaponState weapon, UnitState unit, float seconds = AssaultSeconds)
    {
        float shots = seconds / SimMath.Max(0.1f, w.Match.Definitions.GetUnit(unit.Definition).Weapon!.Interval);
        return weapon.DamagePerShot * (weapon.MagazineCapacity > 0 ? SimMath.Min(shots, weapon.Ammo) : shots);
    }
}
