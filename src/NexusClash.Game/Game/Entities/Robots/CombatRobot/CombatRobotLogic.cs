using System.Collections.Generic;
using System;
using Godot;
using NexusClash.App;
using NexusClash.Data;
using NexusClash.Entities.Buildings;
using NexusClash.Match;
using NexusClash.Systems.Combat;
using NexusClash.Systems.Goods;
using NexusClash.Systems.Orders;

namespace NexusClash.Entities.Robots.CombatRobot;

/// <summary>
/// Shared Combat robot controller for both both sides.
/// Handles idle auto-targeting (enemy Combat robots only), explicit attack orders
/// (any enemy Robot, Building, or Construction site), target-edge weapon range,
/// Magazine consumption, shot cooldowns, Munitions Factory rearming, and order overrides.
/// Ported 1:1 from Unity's CombatRobotLogic.
/// </summary>
public sealed partial class CombatRobotLogic : Node
{
    public static float RearmInteractionReach => MatchConfigSnapshot.GetDefault().CombatRobotRearmReach;

    [Export] private Robot _robot = null!;
    [Export] private MoveToTarget _mover = null!;

    private CombatRobotState _state = CombatRobotState.Idle;
    private int _magazineCapacity;
    private int _currentAmmo;
    private int _damagePerShot;
    private float _shotInterval;
    private float _weaponRange;
    private float _rearmInteractionReach;

    private float _shotCooldown;
    private float _repathCooldown;

    private SideEntity? _explicitTarget;
    private SideEntity? _resumeAttackTarget;
    private Building? _rearmFactory;
    private string _lastStatusNote = string.Empty;

    public event Action<CombatRobotLogic>? AmmoChanged;

    private Robot? OwnerRobot => _robot;
    private MoveToTarget? OwnerMover => _mover;

    public CombatRobotState State => _state;
    public int MagazineCapacity => _magazineCapacity;
    public int CurrentAmmo => _currentAmmo;
    public bool IsMagazineFull => _currentAmmo >= _magazineCapacity;
    public int DamagePerShot => _damagePerShot;
    public float ShotInterval => _shotInterval;
    public float WeaponRange => _weaponRange;
    public float ShotCooldown => _shotCooldown;
    public SideEntity? ExplicitTarget => _explicitTarget;
    public SideEntity? ResumeAttackTarget => _resumeAttackTarget;
    public Building? RearmFactory => _rearmFactory;
    public string LastStatusNote => _lastStatusNote;

    private float ActiveRearmReach => _rearmInteractionReach > 0f ? _rearmInteractionReach : RearmInteractionReach;

    public bool IsAutoFiring(MatchController? match = null)
    {
        Robot? owner = OwnerRobot;
        if (owner == null || !owner.IsAlive || owner.IsNetworkProxy)
        {
            return false;
        }

        if (_state != CombatRobotState.Idle || _currentAmmo <= 0)
        {
            return false;
        }

        MatchController? controller = match ?? MatchController.FindFor(this);
        if (controller == null || controller.HasMatchEnded)
        {
            return false;
        }

        return CombatRobotTargeting.FindNearestEnemyCombatRobotInRange(owner, controller, _weaponRange) != null;
    }

    public string ActivityLabel => CombatRobotTargeting.FormatActivityLabel(_state, _explicitTarget, OwnerMover);

    public override void _Ready()
    {
        if (_magazineCapacity <= 0)
        {
            ApplyDefaultsFromDefinition();
        }
    }

    public void Configure(MatchConfig? config)
    {
        if (config != null)
        {
            _magazineCapacity = Mathf.Max(1, config.CombatRobotMagazineCapacity);
            _damagePerShot = Mathf.Max(1, config.CombatRobotDamage);
            _shotInterval = Mathf.Max(0.05f, config.CombatRobotShotInterval);
            _weaponRange = Mathf.Max(0.5f, config.CombatRobotRange);
            _rearmInteractionReach = config.CombatRobotRearmReach > 0f ? config.CombatRobotRearmReach : RearmInteractionReach;
        }
        else
        {
            ApplyDefaultsFromDefinition();
        }

        // Spec: Combat robots start with empty 24-Ammo Magazines.
        _currentAmmo = 0;
        _shotCooldown = 0f;
        _repathCooldown = 0f;
        _state = CombatRobotState.Idle;
        _explicitTarget = null;
        _resumeAttackTarget = null;
        _rearmFactory = null;
        _lastStatusNote = string.Empty;
        _autoRearm = false;
        AmmoChanged?.Invoke(this);
    }

    public void SetAmmoForTesting(int amount)
    {
        _currentAmmo = Mathf.Clamp(amount, 0, _magazineCapacity);
        AmmoChanged?.Invoke(this);
    }

    internal void ApplyReplicatedState(
        CombatRobotState replicatedState,
        int replicatedAmmo,
        int replicatedCapacity,
        string statusNote)
    {
        if (replicatedCapacity > 0)
        {
            _magazineCapacity = replicatedCapacity;
        }

        int clampedAmmo = Mathf.Clamp(replicatedAmmo, 0, Mathf.Max(0, _magazineCapacity));
        bool ammoChanged = _currentAmmo != clampedAmmo;
        _currentAmmo = clampedAmmo;
        _state = replicatedState;
        _lastStatusNote = statusNote ?? string.Empty;
        if (ammoChanged)
        {
            AmmoChanged?.Invoke(this);
        }
    }

    public void TickCombat(float deltaTime, MatchController? match = null)
    {
        Robot? owner = OwnerRobot;
        MoveToTarget? activeMover = OwnerMover;
        if (owner == null || !owner.IsAlive || owner.IsNetworkProxy)
        {
            return;
        }

        MatchController? controller = match ?? MatchController.FindFor(this);
        if (controller != null && controller.HasMatchEnded)
        {
            return;
        }

        if (deltaTime > 0f)
        {
            if (_shotCooldown > 0f)
            {
                _shotCooldown = Mathf.Max(0f, _shotCooldown - deltaTime);
            }

            if (_repathCooldown > 0f)
            {
                _repathCooldown = Mathf.Max(0f, _repathCooldown - deltaTime);
            }
        }

        switch (_state)
        {
            case CombatRobotState.Idle:
                TickIdle(owner, controller);
                break;
            case CombatRobotState.Moving:
                TickMoving(activeMover);
                break;
            case CombatRobotState.Attacking:
                TickAttacking(owner, activeMover, controller);
                break;
            case CombatRobotState.Rearming:
                TickRearming(owner, activeMover, controller);
                break;
            case CombatRobotState.WaitingForAmmo:
                TickWaitingForAmmo(owner, activeMover, controller);
                break;
            case CombatRobotState.AttackMoving:
                TickAttackMoving(owner, activeMover, controller);
                break;
        }
    }

    public void CancelOrdersForMoveOrder()
    {
        _explicitTarget = null;
        _resumeAttackTarget = null;
        _rearmFactory = null;
        _lastStatusNote = string.Empty;
        _state = CombatRobotState.Moving;
    }

    public bool TryIssueAttackOrder(SideEntity? target, out string failureReason, MatchController? match = null)
    {
        Robot? owner = OwnerRobot;
        MoveToTarget? activeMover = OwnerMover;
        MatchController? controller = match ?? MatchController.FindFor(this);

        if (!CombatRobotTargeting.TryResolveAttackOrderTarget(
            owner, activeMover, target, controller, _weaponRange, out bool inRange, out Vector3 attackPoint, out Vector3[]? attackPath, out failureReason))
        {
            return false;
        }

        if (_currentAmmo <= 0 && !_autoRearm)
        {
            failureReason = MagazineEmptyNote;
            return false;
        }

        // Valid attack order overrides any previous order (including an in-progress rearm trip).
        _rearmFactory = null;
        _resumeAttackTarget = null;
        _lastStatusNote = string.Empty;

        if (_currentAmmo <= 0)
        {
            _explicitTarget = null;
            BeginRearming(owner!, activeMover!, target, controller);
            return true;
        }

        _explicitTarget = target;
        _state = CombatRobotState.Attacking;

        if (inRange)
        {
            activeMover!.Stop();
        }
        else if (attackPath != null)
        {
            activeMover!.TryMoveToValidated(attackPoint, attackPath, 0.2f);
        }

        return true;
    }

    public bool TryBeginRearm(MatchController? match = null)
    {
        Robot? owner = OwnerRobot;
        MoveToTarget? activeMover = OwnerMover;
        if (owner == null || activeMover == null)
        {
            return false;
        }

        MatchController? controller = match ?? MatchController.FindFor(this);
        return BeginRearming(owner, activeMover, _explicitTarget, controller);
    }

    public bool TryIssueRearmOrder(Building? targetFactory, out string failureReason, MatchController? match = null)
    {
        Robot? owner = OwnerRobot;
        MoveToTarget? activeMover = OwnerMover;
        MatchController? controller = match ?? MatchController.FindFor(this);

        if (!CombatRobotTargeting.TryResolveRearmOrderTarget(
            owner, activeMover, controller, targetFactory, IsMagazineFull, ActiveRearmReach,
            out Building? chosenFactory, out bool inReach, out Vector3 point, out Vector3[]? path, out failureReason))
        {
            return false;
        }

        _explicitTarget = null;
        _resumeAttackTarget = null;
        _rearmFactory = chosenFactory;
        _lastStatusNote = string.Empty;
        _state = CombatRobotState.Rearming;

        if (inReach)
        {
            activeMover!.Stop();
            TryReloadAtFactory(owner!, activeMover, controller);
        }
        else
        {
            activeMover!.TryMoveToValidated(point, path, 0.2f);
        }

        return true;
    }

    private void TickIdle(Robot owner, MatchController? controller)
    {
        if (controller == null)
        {
            return;
        }

        // Spec: Idle Combat robots automatically target enemy Combat robots in range.
        Robot? autoTarget = CombatRobotTargeting.FindNearestEnemyCombatRobotInRange(owner, controller, _weaponRange);
        if (autoTarget == null)
        {
            return;
        }

        if (_currentAmmo <= 0)
        {
            if (_autoRearm)
            {
                BeginRearming(owner, OwnerMover, null, controller);
            }

            return;
        }

        CombatRobotTargeting.FaceTarget(owner, CombatRobotTargeting.GetEntityWorldPosition(autoTarget));
        if (_shotCooldown <= 0f)
        {
            FireShot(owner, autoTarget, controller);
            if (_currentAmmo <= 0)
            {
                HandleEmptyMagazine(owner, OwnerMover, null, resumeAttackMove: false, controller);
            }
        }
    }

    private void TickMoving(MoveToTarget? activeMover)
    {
        if (activeMover == null || !activeMover.IsMoving || activeMover.HasReachedDestination())
        {
            _state = CombatRobotState.Idle;
        }
    }

    private void TickAttacking(Robot owner, MoveToTarget? activeMover, MatchController? controller)
    {
        if (_explicitTarget == null || !GodotObject.IsInstanceValid(_explicitTarget) || !_explicitTarget.IsAlive || !_explicitTarget.IsInsideTree())
        {
            _explicitTarget = null;
            activeMover?.Stop();
            _state = CombatRobotState.Idle;
            return;
        }

        if (controller != null && controller.FogOfWar != null && controller.FogOfWar.IsInitialized
            && !controller.FogOfWar.CanSideTargetEntity(owner.Side, _explicitTarget))
        {
            _explicitTarget = null;
            activeMover?.Stop();
            _state = CombatRobotState.Idle;
            return;
        }

        if (_currentAmmo <= 0)
        {
            SideEntity pending = _explicitTarget;
            _explicitTarget = null;
            HandleEmptyMagazine(owner, activeMover, pending, resumeAttackMove: false, controller);
            return;
        }

        Vector3 myPos = CombatRobotTargeting.GetRobotWorldPosition(owner);
        float distToEdge = _explicitTarget.GetHorizontalDistanceToEdge(myPos);
        if (distToEdge <= _weaponRange + 0.05f)
        {
            if (activeMover != null && activeMover.IsMoving)
            {
                activeMover.Stop();
            }

            CombatRobotTargeting.FaceTarget(owner, CombatRobotTargeting.GetEntityWorldPosition(_explicitTarget));
            if (_shotCooldown <= 0f)
            {
                SideEntity targetBeforeShot = _explicitTarget;
                FireShot(owner, targetBeforeShot, controller);

                bool targetStillAlive = targetBeforeShot != null && GodotObject.IsInstanceValid(targetBeforeShot) && targetBeforeShot.IsAlive;
                if (_currentAmmo <= 0)
                {
                    _explicitTarget = null;
                    HandleEmptyMagazine(owner, activeMover, targetStillAlive ? targetBeforeShot : null, resumeAttackMove: false, controller);
                }
                else if (!targetStillAlive)
                {
                    _explicitTarget = null;
                    _state = CombatRobotState.Idle;
                }
            }
            return;
        }

        if (activeMover != null && (!activeMover.IsMoving || _repathCooldown <= 0f))
        {
            _repathCooldown = 0.35f;
            if (RobotCommandService.TryFindAttackPoint(activeMover, _explicitTarget, _weaponRange, out Vector3 point, out Vector3[]? path))
            {
                activeMover.TryMoveToValidated(point, path, 0.2f);
            }
            else
            {
                _explicitTarget = null;
                activeMover.Stop();
                _state = CombatRobotState.Idle;
            }
        }
    }

    private void TickRearming(Robot owner, MoveToTarget? activeMover, MatchController? controller)
    {
        if (controller == null)
        {
            StopAndWaitForNewOrder(activeMover, "No MatchController");
            return;
        }

        if (_rearmFactory == null || !GodotObject.IsInstanceValid(_rearmFactory) || !_rearmFactory.IsOperational)
        {
            if (!TrySelectAndMoveToMunitionsFactory(owner, activeMover, controller))
            {
                StopAndWaitForNewOrder(activeMover, "No reachable Munitions Factory");
            }
            return;
        }

        Vector3 myPos = CombatRobotTargeting.GetRobotWorldPosition(owner);
        float reach = ActiveRearmReach;
        if (_rearmFactory.GetHorizontalDistanceToEdge(myPos) <= reach + 0.15f)
        {
            activeMover?.Stop();
            TryReloadAtFactory(owner, activeMover, controller);
            return;
        }

        if (activeMover != null && !activeMover.IsMoving && _repathCooldown <= 0f)
        {
            _repathCooldown = 0.35f;
            if (RobotCommandService.TryFindInteractionPoint(activeMover, _rearmFactory, reach, out Vector3 point, out Vector3[]? path))
            {
                activeMover.TryMoveToValidated(point, path, 0.2f);
            }
            else if (!TrySelectAndMoveToMunitionsFactory(owner, activeMover, controller))
            {
                StopAndWaitForNewOrder(activeMover, "Munitions Factory unreachable");
            }
        }
    }

    private void TickWaitingForAmmo(Robot owner, MoveToTarget? activeMover, MatchController? controller)
    {
        if (controller == null)
        {
            StopAndWaitForNewOrder(activeMover, "No MatchController");
            return;
        }

        if (_rearmFactory == null || !GodotObject.IsInstanceValid(_rearmFactory) || !_rearmFactory.IsOperational)
        {
            if (!TrySelectAndMoveToMunitionsFactory(owner, activeMover, controller))
            {
                StopAndWaitForNewOrder(activeMover, "No reachable Munitions Factory");
            }
            return;
        }

        if (IsRearmSatisfied())
        {
            ResumeAfterRearm(activeMover, controller);
            return;
        }

        Stockpile? stockpile = controller.GetStockpile(owner.Side);
        if (stockpile != null && stockpile.Ammo > 0)
        {
            TryReloadAtFactory(owner, activeMover, controller);
        }
    }

    private void ApplyDefaultsFromDefinition()
    {
        var defaults = MatchConfigSnapshot.GetDefault();
        _magazineCapacity = Mathf.Max(1, defaults.CombatRobotMagazineCapacity);
        _damagePerShot = Mathf.Max(1, defaults.CombatRobotDamage);
        _shotInterval = Mathf.Max(0.05f, defaults.CombatRobotShotInterval);
        _weaponRange = Mathf.Max(0.5f, defaults.CombatRobotRange);
        _rearmInteractionReach = defaults.CombatRobotRearmReach;
    }

    private bool IsRearmSatisfied()
    {
        bool hasPendingAttack = _resumeAttackTarget != null
            && GodotObject.IsInstanceValid(_resumeAttackTarget)
            && _resumeAttackTarget.IsAlive
            && _resumeAttackTarget.IsInsideTree();
        return hasPendingAttack ? _currentAmmo > 0 : _currentAmmo >= _magazineCapacity;
    }

    private bool BeginRearming(Robot owner, MoveToTarget? activeMover, SideEntity? targetToResume, MatchController? controller)
    {
        _resumeAttackTarget = targetToResume != null && GodotObject.IsInstanceValid(targetToResume) && targetToResume.IsAlive
            ? targetToResume
            : null;
        _explicitTarget = null;

        if (controller == null || !TrySelectAndMoveToMunitionsFactory(owner, activeMover, controller))
        {
            StopAndWaitForNewOrder(activeMover, "No reachable Munitions Factory");
            return false;
        }

        return true;
    }

    private bool TrySelectAndMoveToMunitionsFactory(Robot owner, MoveToTarget? activeMover, MatchController controller)
    {
        _rearmFactory = null;
        if (!CombatRobotTargeting.TryFindNearestReachableMunitionsFactory(
            owner, activeMover, controller, ActiveRearmReach, out Building? candidate, out bool inReach, out Vector3 point, out Vector3[]? path))
        {
            return false;
        }

        _rearmFactory = candidate;
        _state = CombatRobotState.Rearming;
        _lastStatusNote = string.Empty;

        if (inReach)
        {
            activeMover?.Stop();
            TryReloadAtFactory(owner, activeMover, controller);
        }
        else
        {
            activeMover?.TryMoveToValidated(point, path, 0.2f);
        }

        return true;
    }

    private void TryReloadAtFactory(Robot owner, MoveToTarget? activeMover, MatchController? controller)
    {
        int taken = CombatRobotTargeting.SpendReloadAmmo(owner, controller, _magazineCapacity, _currentAmmo);
        if (taken > 0)
        {
            _currentAmmo += taken;
            AmmoChanged?.Invoke(this);
        }

        if (IsRearmSatisfied())
        {
            ResumeAfterRearm(activeMover, controller);
        }
        else
        {
            _state = CombatRobotState.WaitingForAmmo;
            _lastStatusNote = "Waiting for Ammo";
            activeMover?.Stop();
        }
    }

    private void ResumeAfterRearm(MoveToTarget? activeMover, MatchController? controller)
    {
        SideEntity? pending = _resumeAttackTarget;
        _rearmFactory = null;
        _resumeAttackTarget = null;
        _lastStatusNote = string.Empty;

        if (pending != null && GodotObject.IsInstanceValid(pending) && pending.IsAlive && pending.IsInsideTree())
        {
            if (TryIssueAttackOrder(pending, out _, controller))
            {
                return;
            }
        }

        _state = CombatRobotState.Idle;
        activeMover?.Stop();
    }

    private void StopAndWaitForNewOrder(MoveToTarget? activeMover, string reason)
    {
        _rearmFactory = null;
        _explicitTarget = null;
        _resumeAttackTarget = null;
        _lastStatusNote = reason;
        _state = CombatRobotState.Idle;
        activeMover?.Stop();
        MatchController.FindFor(_robot ?? (Node)this)?.NotifyCombatRobotStoppedWithNote(this, reason);
    }

    private void FireShot(Robot owner, SideEntity target, MatchController? controller)
    {
        if (_currentAmmo <= 0 || target == null || !GodotObject.IsInstanceValid(target) || !target.IsAlive)
        {
            return;
        }

        _currentAmmo--;
        _shotCooldown = _shotInterval;
        AmmoChanged?.Invoke(this);
        CombatRobotTargeting.ApplyShotEffects(owner, target, _damagePerShot, controller);
    }
}
