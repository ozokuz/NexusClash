using System.Numerics;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Matches;

namespace NexusClash.Simulation.Combat;

/// <summary>
/// The weapon part of a Unit that can attack, with its Magazine when it has one, and its combat
/// Orders in a <see cref="Match"/>: its target by id, the target it goes back to after Rearming, the
/// building it Rearms at, its Attack-move and its Auto-rearm setting. Magazines start empty.
/// </summary>
public sealed class WeaponState
{
    private int _order;
    private bool _picksTargets;
    private bool _firesFreely;
    private int _magazineCapacity;
    private int _ammo;
    private int _damagePerShot;
    private float _shotInterval;
    private float _woundedAttackSpeed;
    private float _weaponRange;
    private float _rearmReach;
    private float _shotCooldown;
    private int _targetId;
    private int _targetStatus;
    private int _resumeTarget;
    private int _rearmStation;
    private int _stop;
    private Vector3 _attackMovePoint;
    private float _attackMoveStoppingDistance;
    private bool _attackMoveHalted;
    private bool _autoRearm;

    /// <summary>What it does without a shot; null for one that can do nothing then. From its definition, so not walked.</summary>
    private StickRecord? _stick;

    internal WeaponState()
    {
    }

    internal WeaponState(WeaponRecord record, float interactionReach) => Take(record, interactionReach);

    /// <summary>Takes the values of <paramref name="record"/>; its Order and target stay, but for a charge, which it lets go.</summary>
    internal void Take(WeaponRecord record, float interactionReach)
    {
        if (Order == CombatOrder.Charging)
        {
            ClearOrder();
        }

        _picksTargets = record.PicksTargets;
        _firesFreely = record.FiresFreely;
        _magazineCapacity = record.Magazine is MagazineRecord magazine ? SimMath.Max(1, magazine.Capacity) : 0;
        _damagePerShot = SimMath.Max(1, record.Damage);
        _shotInterval = SimMath.Max(0.05f, record.Interval);
        _woundedAttackSpeed = record.WoundedAttackSpeed;
        _weaponRange = SimMath.Max(0.5f, record.Range);
        _rearmReach = interactionReach;
        _stick = record.Stick;
        Charge = record.Charge is ChargeRecord charge ? new ChargeState(charge) : null;
    }

    public CombatOrder Order { get => (CombatOrder)_order; internal set => _order = (int)value; }

    /// <summary>True when it picks targets by itself, while Idle and on an Attack-move.</summary>
    public bool PicksTargets => _picksTargets;

    /// <summary>True when it shoots, from a Magazine or without one; false for a melee weapon, and for one that is a stick now.</summary>
    public bool IsRanged => (HasMagazine && !UsesStick) || _firesFreely;

    /// <summary>True when it shoots from a Magazine that needs Rearming.</summary>
    public bool HasMagazine => _magazineCapacity > 0;

    /// <summary>How many shots its Magazine holds; 0 without one.</summary>
    public int MagazineCapacity => _magazineCapacity;
    public int Ammo { get => _ammo; internal set => _ammo = SimMath.Clamp(value, 0, _magazineCapacity); }
    public bool IsMagazineFull => _ammo >= _magazineCapacity;

    /// <summary>True when it has a shot to fire or needs none.</summary>
    public bool IsLoaded => !HasMagazine || _ammo > 0;

    /// <summary>True when its Magazine is empty and it strikes with it instead.</summary>
    public bool UsesStick => StickInHand != null;

    private StickRecord? StickInHand => IsLoaded ? null : _stick;

    /// <summary>True when it can fire or strike.</summary>
    public bool CanStrike => IsLoaded || UsesStick;
    public int DamagePerShot => StickInHand?.Damage ?? _damagePerShot;
    public float ShotInterval => _shotInterval;

    /// <summary>How fast it attacks when its Unit has no HP left, as a share of its speed unhurt.</summary>
    public float WoundedAttackSpeed => _woundedAttackSpeed;
    public float WeaponRange => StickInHand?.Range ?? _weaponRange;

    internal void TakeStick(StickRecord? stick) => _stick = stick;

    /// <summary>How close to a Munitions Factory's edge it must stand to Rearm.</summary>
    public float RearmReach => _rearmReach;

    public float ShotCooldown { get => _shotCooldown; internal set => _shotCooldown = value; }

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

    /// <summary>How it goes for enemies past its range; null when it only fights those within it.</summary>
    public ChargeState? Charge { get; private set; }

    /// <summary>True when it goes to Rearm by itself once its Magazine runs empty.</summary>
    public bool AutoRearm { get => _autoRearm; internal set => _autoRearm = value; }

    /// <summary>Drops its combat Order and everything it worked on, leaving it Idle; its Ammo and Auto-rearm setting stay.</summary>
    internal void ClearOrder()
    {
        Target = CombatTarget.None;
        ResumeTarget = EntityId.None;
        RearmStation = EntityId.None;
        Stop = CombatStop.None;
        DropCharge();
        Order = CombatOrder.Idle;
    }

    /// <summary>Lets go of the enemy it charges, if any.</summary>
    internal void DropCharge()
    {
        if (Charge != null)
        {
            Charge.Target = EntityId.None;
        }
    }

    internal void Walk(IStateWalker walker)
    {
        walker.Walk(ref _order);
        walker.Walk(ref _picksTargets);
        walker.Walk(ref _firesFreely);
        walker.Walk(ref _magazineCapacity);
        walker.Walk(ref _ammo);
        walker.Walk(ref _damagePerShot);
        walker.Walk(ref _shotInterval);
        walker.Walk(ref _woundedAttackSpeed);
        walker.Walk(ref _weaponRange);
        walker.Walk(ref _rearmReach);
        walker.Walk(ref _shotCooldown);
        walker.Walk(ref _targetId);
        walker.Walk(ref _targetStatus);
        walker.Walk(ref _resumeTarget);
        walker.Walk(ref _rearmStation);
        walker.Walk(ref _stop);
        walker.Walk(ref _attackMovePoint);
        walker.Walk(ref _attackMoveStoppingDistance);
        walker.Walk(ref _attackMoveHalted);
        walker.Walk(ref _autoRearm);
        bool charges = Charge != null;
        walker.Walk(ref charges);
        if (walker.IsReading)
        {
            Charge = charges ? new ChargeState() : null;
        }

        Charge?.Walk(walker);
    }
}
