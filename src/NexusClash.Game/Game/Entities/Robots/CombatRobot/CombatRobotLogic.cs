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

    [Export] private Robot robot = null!;
    [Export] private MoveToTarget mover = null!;

    private CombatRobotState state = CombatRobotState.Idle;
    private int magazineCapacity;
    private int currentAmmo;
    private int damagePerShot;
    private float shotInterval;
    private float weaponRange;
    private float rearmInteractionReach;

    private float shotCooldown;
    private float repathCooldown;

    private SideEntity? explicitTarget;
    private SideEntity? resumeAttackTarget;
    private Building? rearmFactory;
    private string lastStatusNote = string.Empty;

    public event Action<CombatRobotLogic>? AmmoChanged;

    private Robot? OwnerRobot => robot;
    private MoveToTarget? OwnerMover => mover;

    public CombatRobotState State => state;
    public int MagazineCapacity => magazineCapacity;
    public int CurrentAmmo => currentAmmo;
    public bool IsMagazineFull => currentAmmo >= magazineCapacity;
    public int DamagePerShot => damagePerShot;
    public float ShotInterval => shotInterval;
    public float WeaponRange => weaponRange;
    public float ShotCooldown => shotCooldown;
    public SideEntity? ExplicitTarget => explicitTarget;
    public SideEntity? ResumeAttackTarget => resumeAttackTarget;
    public Building? RearmFactory => rearmFactory;
    public string LastStatusNote => lastStatusNote;

    private float ActiveRearmReach => rearmInteractionReach > 0f ? rearmInteractionReach : RearmInteractionReach;

    public bool IsAutoFiring(MatchController? match = null)
    {
        Robot? owner = OwnerRobot;
        if (owner == null || !owner.IsAlive || owner.IsNetworkProxy)
        {
            return false;
        }

        if (state != CombatRobotState.Idle || currentAmmo <= 0)
        {
            return false;
        }

        MatchController? controller = match ?? MatchController.FindFor(this);
        if (controller == null || controller.HasMatchEnded)
        {
            return false;
        }

        return CombatRobotTargeting.FindNearestEnemyCombatRobotInRange(owner, controller, weaponRange) != null;
    }

    public string ActivityLabel => CombatRobotTargeting.FormatActivityLabel(state, explicitTarget, OwnerMover);

    public override void _Ready()
    {
        if (magazineCapacity <= 0)
        {
            ApplyDefaultsFromDefinition();
        }
    }

    public void Configure(MatchConfig? config)
    {
        if (config != null)
        {
            magazineCapacity = Mathf.Max(1, config.CombatRobotMagazineCapacity);
            damagePerShot = Mathf.Max(1, config.CombatRobotDamage);
            shotInterval = Mathf.Max(0.05f, config.CombatRobotShotInterval);
            weaponRange = Mathf.Max(0.5f, config.CombatRobotRange);
            rearmInteractionReach = config.CombatRobotRearmReach > 0f ? config.CombatRobotRearmReach : RearmInteractionReach;
        }
        else
        {
            ApplyDefaultsFromDefinition();
        }

        // Spec: Combat robots start with empty 24-Ammo Magazines.
        currentAmmo = 0;
        shotCooldown = 0f;
        repathCooldown = 0f;
        state = CombatRobotState.Idle;
        explicitTarget = null;
        resumeAttackTarget = null;
        rearmFactory = null;
        lastStatusNote = string.Empty;
        autoRearm = false;
        AmmoChanged?.Invoke(this);
    }

    public void SetAmmoForTesting(int amount)
    {
        currentAmmo = Mathf.Clamp(amount, 0, magazineCapacity);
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
            magazineCapacity = replicatedCapacity;
        }

        int clampedAmmo = Mathf.Clamp(replicatedAmmo, 0, Mathf.Max(0, magazineCapacity));
        bool ammoChanged = currentAmmo != clampedAmmo;
        currentAmmo = clampedAmmo;
        state = replicatedState;
        lastStatusNote = statusNote ?? string.Empty;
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
            if (shotCooldown > 0f)
            {
                shotCooldown = Mathf.Max(0f, shotCooldown - deltaTime);
            }

            if (repathCooldown > 0f)
            {
                repathCooldown = Mathf.Max(0f, repathCooldown - deltaTime);
            }
        }

        switch (state)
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
        explicitTarget = null;
        resumeAttackTarget = null;
        rearmFactory = null;
        lastStatusNote = string.Empty;
        state = CombatRobotState.Moving;
    }

    public bool TryIssueAttackOrder(SideEntity? target, out string failureReason, MatchController? match = null)
    {
        Robot? owner = OwnerRobot;
        MoveToTarget? activeMover = OwnerMover;
        MatchController? controller = match ?? MatchController.FindFor(this);

        if (!CombatRobotTargeting.TryResolveAttackOrderTarget(
            owner, activeMover, target, controller, weaponRange, out bool inRange, out Vector3 attackPoint, out Vector3[]? attackPath, out failureReason))
        {
            return false;
        }

        if (currentAmmo <= 0 && !autoRearm)
        {
            failureReason = MagazineEmptyNote;
            return false;
        }

        // Valid attack order overrides any previous order (including an in-progress rearm trip).
        rearmFactory = null;
        resumeAttackTarget = null;
        lastStatusNote = string.Empty;

        if (currentAmmo <= 0)
        {
            explicitTarget = null;
            BeginRearming(owner!, activeMover!, target, controller);
            return true;
        }

        explicitTarget = target;
        state = CombatRobotState.Attacking;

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
        return BeginRearming(owner, activeMover, explicitTarget, controller);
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

        explicitTarget = null;
        resumeAttackTarget = null;
        rearmFactory = chosenFactory;
        lastStatusNote = string.Empty;
        state = CombatRobotState.Rearming;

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
        Robot? autoTarget = CombatRobotTargeting.FindNearestEnemyCombatRobotInRange(owner, controller, weaponRange);
        if (autoTarget == null)
        {
            return;
        }

        if (currentAmmo <= 0)
        {
            if (autoRearm)
            {
                BeginRearming(owner, OwnerMover, null, controller);
            }

            return;
        }

        CombatRobotTargeting.FaceTarget(owner, CombatRobotTargeting.GetEntityWorldPosition(autoTarget));
        if (shotCooldown <= 0f)
        {
            FireShot(owner, autoTarget, controller);
            if (currentAmmo <= 0)
            {
                HandleEmptyMagazine(owner, OwnerMover, null, resumeAttackMove: false, controller);
            }
        }
    }

    private void TickMoving(MoveToTarget? activeMover)
    {
        if (activeMover == null || !activeMover.IsMoving || activeMover.HasReachedDestination())
        {
            state = CombatRobotState.Idle;
        }
    }

    private void TickAttacking(Robot owner, MoveToTarget? activeMover, MatchController? controller)
    {
        if (explicitTarget == null || !GodotObject.IsInstanceValid(explicitTarget) || !explicitTarget.IsAlive || !explicitTarget.IsInsideTree())
        {
            explicitTarget = null;
            activeMover?.Stop();
            state = CombatRobotState.Idle;
            return;
        }

        if (controller != null && controller.FogOfWar != null && controller.FogOfWar.IsInitialized
            && !controller.FogOfWar.CanSideTargetEntity(owner.Side, explicitTarget))
        {
            explicitTarget = null;
            activeMover?.Stop();
            state = CombatRobotState.Idle;
            return;
        }

        if (currentAmmo <= 0)
        {
            SideEntity pending = explicitTarget;
            explicitTarget = null;
            HandleEmptyMagazine(owner, activeMover, pending, resumeAttackMove: false, controller);
            return;
        }

        Vector3 myPos = CombatRobotTargeting.GetRobotWorldPosition(owner);
        float distToEdge = explicitTarget.GetHorizontalDistanceToEdge(myPos);
        if (distToEdge <= weaponRange + 0.05f)
        {
            if (activeMover != null && activeMover.IsMoving)
            {
                activeMover.Stop();
            }

            CombatRobotTargeting.FaceTarget(owner, CombatRobotTargeting.GetEntityWorldPosition(explicitTarget));
            if (shotCooldown <= 0f)
            {
                SideEntity targetBeforeShot = explicitTarget;
                FireShot(owner, targetBeforeShot, controller);

                bool targetStillAlive = targetBeforeShot != null && GodotObject.IsInstanceValid(targetBeforeShot) && targetBeforeShot.IsAlive;
                if (currentAmmo <= 0)
                {
                    explicitTarget = null;
                    HandleEmptyMagazine(owner, activeMover, targetStillAlive ? targetBeforeShot : null, resumeAttackMove: false, controller);
                }
                else if (!targetStillAlive)
                {
                    explicitTarget = null;
                    state = CombatRobotState.Idle;
                }
            }
            return;
        }

        if (activeMover != null && (!activeMover.IsMoving || repathCooldown <= 0f))
        {
            repathCooldown = 0.35f;
            if (RobotCommandService.TryFindAttackPoint(activeMover, explicitTarget, weaponRange, out Vector3 point, out Vector3[]? path))
            {
                activeMover.TryMoveToValidated(point, path, 0.2f);
            }
            else
            {
                explicitTarget = null;
                activeMover.Stop();
                state = CombatRobotState.Idle;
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

        if (rearmFactory == null || !GodotObject.IsInstanceValid(rearmFactory) || !rearmFactory.IsOperational)
        {
            if (!TrySelectAndMoveToMunitionsFactory(owner, activeMover, controller))
            {
                StopAndWaitForNewOrder(activeMover, "No reachable Munitions Factory");
            }
            return;
        }

        Vector3 myPos = CombatRobotTargeting.GetRobotWorldPosition(owner);
        float reach = ActiveRearmReach;
        if (rearmFactory.GetHorizontalDistanceToEdge(myPos) <= reach + 0.15f)
        {
            activeMover?.Stop();
            TryReloadAtFactory(owner, activeMover, controller);
            return;
        }

        if (activeMover != null && !activeMover.IsMoving && repathCooldown <= 0f)
        {
            repathCooldown = 0.35f;
            if (RobotCommandService.TryFindInteractionPoint(activeMover, rearmFactory, reach, out Vector3 point, out Vector3[]? path))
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

        if (rearmFactory == null || !GodotObject.IsInstanceValid(rearmFactory) || !rearmFactory.IsOperational)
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
        magazineCapacity = Mathf.Max(1, defaults.CombatRobotMagazineCapacity);
        damagePerShot = Mathf.Max(1, defaults.CombatRobotDamage);
        shotInterval = Mathf.Max(0.05f, defaults.CombatRobotShotInterval);
        weaponRange = Mathf.Max(0.5f, defaults.CombatRobotRange);
        rearmInteractionReach = defaults.CombatRobotRearmReach;
    }

    private bool IsRearmSatisfied()
    {
        bool hasPendingAttack = resumeAttackTarget != null
            && GodotObject.IsInstanceValid(resumeAttackTarget)
            && resumeAttackTarget.IsAlive
            && resumeAttackTarget.IsInsideTree();
        return hasPendingAttack ? currentAmmo > 0 : currentAmmo >= magazineCapacity;
    }

    private bool BeginRearming(Robot owner, MoveToTarget? activeMover, SideEntity? targetToResume, MatchController? controller)
    {
        resumeAttackTarget = targetToResume != null && GodotObject.IsInstanceValid(targetToResume) && targetToResume.IsAlive
            ? targetToResume
            : null;
        explicitTarget = null;

        if (controller == null || !TrySelectAndMoveToMunitionsFactory(owner, activeMover, controller))
        {
            StopAndWaitForNewOrder(activeMover, "No reachable Munitions Factory");
            return false;
        }

        return true;
    }

    private bool TrySelectAndMoveToMunitionsFactory(Robot owner, MoveToTarget? activeMover, MatchController controller)
    {
        rearmFactory = null;
        if (!CombatRobotTargeting.TryFindNearestReachableMunitionsFactory(
            owner, activeMover, controller, ActiveRearmReach, out Building? candidate, out bool inReach, out Vector3 point, out Vector3[]? path))
        {
            return false;
        }

        rearmFactory = candidate;
        state = CombatRobotState.Rearming;
        lastStatusNote = string.Empty;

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
        int taken = CombatRobotTargeting.SpendReloadAmmo(owner, controller, magazineCapacity, currentAmmo);
        if (taken > 0)
        {
            currentAmmo += taken;
            AmmoChanged?.Invoke(this);
        }

        if (IsRearmSatisfied())
        {
            ResumeAfterRearm(activeMover, controller);
        }
        else
        {
            state = CombatRobotState.WaitingForAmmo;
            lastStatusNote = "Waiting for Ammo";
            activeMover?.Stop();
        }
    }

    private void ResumeAfterRearm(MoveToTarget? activeMover, MatchController? controller)
    {
        SideEntity? pending = resumeAttackTarget;
        rearmFactory = null;
        resumeAttackTarget = null;
        lastStatusNote = string.Empty;

        if (pending != null && GodotObject.IsInstanceValid(pending) && pending.IsAlive && pending.IsInsideTree())
        {
            if (TryIssueAttackOrder(pending, out _, controller))
            {
                return;
            }
        }

        state = CombatRobotState.Idle;
        activeMover?.Stop();
    }

    private void StopAndWaitForNewOrder(MoveToTarget? activeMover, string reason)
    {
        rearmFactory = null;
        explicitTarget = null;
        resumeAttackTarget = null;
        lastStatusNote = reason;
        state = CombatRobotState.Idle;
        activeMover?.Stop();
        MatchController.FindFor(robot ?? (Node)this)?.NotifyCombatRobotStoppedWithNote(this, reason);
    }

    private void FireShot(Robot owner, SideEntity target, MatchController? controller)
    {
        if (currentAmmo <= 0 || target == null || !GodotObject.IsInstanceValid(target) || !target.IsAlive)
        {
            return;
        }

        currentAmmo--;
        shotCooldown = shotInterval;
        AmmoChanged?.Invoke(this);
        CombatRobotTargeting.ApplyShotEffects(owner, target, damagePerShot, controller);
    }
}
