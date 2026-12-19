using System.Numerics;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Matches;

namespace NexusClash.Simulation.Combat;

/// <summary>
/// A Combat robot's weapon, Magazine and Orders in a <see cref="Match"/>: its target by id, the
/// target it goes back to after Rearming, the Munitions Factory it Rearms at, its Attack-move and
/// its Auto-rearm setting. Combat robots start with an empty Magazine.
/// </summary>
public sealed class CombatState
{
    private int _order;
    private int _magazineCapacity;
    private int _ammo;
    private int _damagePerShot;
    private float _shotInterval;
    private float _weaponRange;
    private float _rearmReach;
    private float _shotCooldown;
    private float _repathCooldown;
    private int _targetId;
    private int _targetStatus;
    private int _resumeTarget;
    private int _rearmStation;
    private int _stop;
    private Vector3 _attackMovePoint;
    private float _attackMoveStoppingDistance;
    private bool _attackMoveHalted;
    private bool _autoRearm;

    internal CombatState()
    {
    }

    internal CombatState(RobotRecord record)
    {
        _magazineCapacity = SimMath.Max(1, record.MagazineCapacity);
        _damagePerShot = SimMath.Max(1, record.WeaponDamage);
        _shotInterval = SimMath.Max(0.05f, record.AttackInterval);
        _weaponRange = SimMath.Max(0.5f, record.AttackRange);
        _rearmReach = record.InteractionReach;
    }

    public CombatOrder Order { get => (CombatOrder)_order; internal set => _order = (int)value; }
    public int MagazineCapacity => _magazineCapacity;
    public int Ammo { get => _ammo; internal set => _ammo = SimMath.Clamp(value, 0, _magazineCapacity); }
    public bool IsMagazineFull => _ammo >= _magazineCapacity;
    public int DamagePerShot => _damagePerShot;
    public float ShotInterval => _shotInterval;
    public float WeaponRange => _weaponRange;

    /// <summary>How close to a Munitions Factory's edge it must stand to Rearm.</summary>
    public float RearmReach => _rearmReach;

    public float ShotCooldown { get => _shotCooldown; internal set => _shotCooldown = value; }
    internal float RepathCooldown { get => _repathCooldown; set => _repathCooldown = value; }

    /// <summary>What it attacks: none, a live target, or the target it was attacking when that was destroyed.</summary>
    public CombatTarget Target
    {
        get => new(new EntityId(_targetId), (TargetStatus)_targetStatus);
        internal set
        {
            _targetId = value.Id.Value;
            _targetStatus = (int)value.Status;
        }
    }

    /// <summary>The target it attacks again once Rearmed; none when it only fills its Magazine.</summary>
    public EntityId ResumeTarget { get => new(_resumeTarget); internal set => _resumeTarget = value.Value; }

    /// <summary>The Munitions Factory it Rearms at; none when not Rearming.</summary>
    public EntityId RearmStation { get => new(_rearmStation); internal set => _rearmStation = value.Value; }

    /// <summary>Why it last stopped or waits.</summary>
    public CombatStop Stop { get => (CombatStop)_stop; internal set => _stop = (int)value; }

    /// <summary>Where its Attack-move heads; meaningful while <see cref="Order"/> is <see cref="CombatOrder.AttackMoving"/>.</summary>
    public Vector3 AttackMovePoint { get => _attackMovePoint; internal set => _attackMovePoint = value; }
    public float AttackMoveStoppingDistance { get => _attackMoveStoppingDistance; internal set => _attackMoveStoppingDistance = value; }
    internal bool AttackMoveHalted { get => _attackMoveHalted; set => _attackMoveHalted = value; }

    /// <summary>True when it goes to Rearm by itself once its Magazine runs empty.</summary>
    public bool AutoRearm { get => _autoRearm; internal set => _autoRearm = value; }

    internal void Walk(IStateWalker walker)
    {
        walker.Walk(ref _order);
        walker.Walk(ref _magazineCapacity);
        walker.Walk(ref _ammo);
        walker.Walk(ref _damagePerShot);
        walker.Walk(ref _shotInterval);
        walker.Walk(ref _weaponRange);
        walker.Walk(ref _rearmReach);
        walker.Walk(ref _shotCooldown);
        walker.Walk(ref _repathCooldown);
        walker.Walk(ref _targetId);
        walker.Walk(ref _targetStatus);
        walker.Walk(ref _resumeTarget);
        walker.Walk(ref _rearmStation);
        walker.Walk(ref _stop);
        walker.Walk(ref _attackMovePoint);
        walker.Walk(ref _attackMoveStoppingDistance);
        walker.Walk(ref _attackMoveHalted);
        walker.Walk(ref _autoRearm);
    }
}
