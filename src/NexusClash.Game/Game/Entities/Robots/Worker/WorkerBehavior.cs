using Godot;
using NexusClash.App;
using NexusClash.Data;
using NexusClash.Entities.Buildings;
using NexusClash.Entities.Deposits;
using NexusClash.Match;
using NexusClash.Systems.Goods;
using NexusClash.Systems.Orders;

namespace NexusClash.Entities.Robots.Worker;

/// <summary>
/// Drives a Worker Robot's Resource Station assignment, Deposit trips,
/// finite extraction, unloading, cargo retention when a Station is destroyed,
/// construction site work, and explicit melee attacks.
/// </summary>
public sealed partial class WorkerBehavior : Node
{
    public static float InteractionReach => WorkerOrderPlanner.GetInteractionReach();

    [Export] private Robot robot = null!;
    private WorkerState state = WorkerState.Idle;
    private Building? assignedStation;
    private Building? stationAfterUnload;
    private Building? assignedConstructionSite;
    private Deposit? targetDeposit;
    private SideEntity? attackTarget;

    private RawResourceType cargoType = RawResourceType.Wood;
    private int cargoAmount;
    private bool oneTimeDelivery;

    private float gatherUnitTimer;
    private float unloadTimer;
    private float meleeCooldown;
    private float repathCooldown;

    private Robot? OwnerRobot => robot;

    public WorkerState State => state;
    public Building? AssignedStation => assignedStation;
    public Building? AssignedConstructionSite => assignedConstructionSite;
    public Deposit? TargetDeposit => targetDeposit;
    public SideEntity? AttackTarget => attackTarget;
    public float MeleeCooldown => meleeCooldown;
    public RawResourceType CargoType => cargoType;
    public int CargoAmount => cargoAmount;
    public bool HasCargo => cargoAmount > 0;
    public bool IsOneTimeDelivery => oneTimeDelivery;

    public bool IsActivelyBuilding(Building? site)
    {
        if (site == null || !GodotObject.IsInstanceValid(site) || !site.IsAlive || !site.IsUnderConstruction)
        {
            return false;
        }

        Robot? owner = OwnerRobot;
        if (owner == null || !owner.IsAlive || owner.Side != site.Side)
        {
            return false;
        }

        return state == WorkerState.Building
            && assignedConstructionSite == site
            && WorkerOrderPlanner.IsWithinReach(owner, site.GetClosestEdgePoint(WorkerOrderPlanner.GetRobotWorldPosition(owner)), InteractionReach);
    }

    public int CarryCapacity => WorkerOrderPlanner.GetCarryCapacity(MatchController.FindFor(OwnerRobot ?? (Node)this));
    public int MeleeDamage => WorkerOrderPlanner.GetMeleeDamage(MatchController.FindFor(OwnerRobot ?? (Node)this));
    public float MeleeInterval => WorkerOrderPlanner.GetMeleeInterval(MatchController.FindFor(OwnerRobot ?? (Node)this));
    public float MeleeRange => WorkerOrderPlanner.GetMeleeRange(MatchController.FindFor(OwnerRobot ?? (Node)this));

    public string ActivityLabel => WorkerOrderPlanner.FormatActivityLabel(
        state, targetDeposit, assignedStation, oneTimeDelivery, cargoType, assignedConstructionSite, attackTarget, OwnerRobot);

    public override void _ExitTree()
    {
        UnsubscribeFromStation();
        ClearConstructionAssignment();
    }

    internal void HandleRobotDied()
    {
        ClearActiveOrderFieldsPreservingCargo();
    }

    public void TickWorker(float deltaTime, MatchController? match = null)
    {
        Robot? owner = OwnerRobot;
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
            if (meleeCooldown > 0f)
            {
                meleeCooldown = Mathf.Max(0f, meleeCooldown - deltaTime);
            }

            if (repathCooldown > 0f)
            {
                repathCooldown -= deltaTime;
            }
        }

        switch (state)
        {
            case WorkerState.MovingToDeposit: TickMovingToDeposit(); break;
            case WorkerState.Gathering: TickGathering(deltaTime, controller); break;
            case WorkerState.MovingToStation: TickMovingToStation(); break;
            case WorkerState.Unloading: TickUnloading(deltaTime, controller); break;
            case WorkerState.MovingToConstructionSite: TickMovingToConstructionSite(); break;
            case WorkerState.Building: TickBuilding(); break;
            case WorkerState.Attacking: TickAttacking(controller); break;
        }
    }

    public bool TryAssignToStation(Building? station, out string failureReason)
    {
        Robot? owner = OwnerRobot;
        if (!WorkerOrderPlanner.TryValidateStationOrder(
            owner, station, cargoAmount, cargoType, requireCargo: false,
            out RawResourceType stationResourceType, out bool alreadyInReach, out Vector3 stationPoint, out Vector3[]? stationPath, out failureReason))
        {
            return false;
        }

        MoveToTarget mover = owner!.Mover!;

        if (HasCargo)
        {
            Building? cargoStation = station;
            if (cargoType != stationResourceType && !WorkerOrderPlanner.TryFindClosestCargoStation(
                owner!, mover, cargoType, out cargoStation, out alreadyInReach, out stationPoint, out stationPath))
            {
                failureReason = $"No reachable {cargoType} Station for cargo";
                return false;
            }

            ClearActiveOrderFieldsPreservingCargo();
            stationAfterUnload = cargoStation == station ? null : station;
            BeginStationTrip(cargoStation, mover, alreadyInReach, stationPoint, stationPath);
            return true;
        }

        // Otherwise require a reachable matching Deposit within station range.
        if (!WorkerOrderPlanner.TryFindReachableDeposit(owner, station, stationResourceType, out Deposit? deposit, out Vector3 depositPoint, out Vector3[]? depositPath))
        {
            failureReason = "No reachable Deposit in range";
            return false;
        }

        ClearActiveOrderFieldsPreservingCargo();
        SetAssignedStation(station);
        targetDeposit = deposit;
        state = WorkerState.MovingToDeposit;
        mover.TryMoveToValidated(depositPoint, depositPath, 0.25f);
        return true;
    }

    public bool TryAssignToConstructionSite(Building? site, out string failureReason)
    {
        Robot? owner = OwnerRobot;
        if (!WorkerOrderPlanner.TryValidateConstructionOrder(
            owner, site, out bool alreadyInReach, out Vector3 sitePoint, out Vector3[]? sitePath, out failureReason))
        {
            return false;
        }

        MoveToTarget mover = owner!.Mover!;
        ClearActiveOrderFieldsPreservingCargo();
        SetAssignedConstructionSite(site);
        if (alreadyInReach)
        {
            mover.Stop();
            state = WorkerState.Building;
        }
        else
        {
            state = WorkerState.MovingToConstructionSite;
            mover.TryMoveToValidated(sitePoint, sitePath, 0.25f);
        }

        return true;
    }

    public bool TryDeliverCargo(Building? station, out string failureReason)
    {
        Robot? owner = OwnerRobot;
        if (!WorkerOrderPlanner.TryValidateStationOrder(
            owner, station, cargoAmount, cargoType, requireCargo: true,
            out _, out bool alreadyInReach, out Vector3 stationPoint, out Vector3[]? stationPath, out failureReason))
        {
            return false;
        }

        MoveToTarget mover = owner!.Mover!;
        ClearActiveOrderFieldsPreservingCargo();
        oneTimeDelivery = true;
        BeginStationTrip(station, mover, alreadyInReach, stationPoint, stationPath);
        return true;
    }

    public bool TryIssueAttackOrder(SideEntity? target, out string failureReason, MatchController? match = null)
    {
        Robot? owner = OwnerRobot;
        MatchController? controller = match ?? MatchController.FindFor(this);
        if (!WorkerOrderPlanner.TryValidateAttackOrder(
            owner, target, controller, out bool inRange, out Vector3 attackPoint, out Vector3[]? attackPath, out failureReason))
        {
            return false;
        }

        MoveToTarget mover = owner!.Mover!;
        ClearActiveOrderFieldsPreservingCargo();
        attackTarget = target;
        state = WorkerState.Attacking;

        if (inRange)
        {
            mover.Stop();
        }
        else if (attackPath != null)
        {
            mover.TryMoveToValidated(attackPoint, attackPath, 0.2f);
        }

        return true;
    }

    public void ApplyReplicatedState(
        WorkerState replicatedState,
        RawResourceType replicatedCargoType,
        int replicatedCargoAmount,
        Building? replicatedAssignedStation,
        bool replicatedOneTimeDelivery = false,
        Building? replicatedConstructionSite = null)
    {
        state = replicatedState;
        cargoType = replicatedCargoType;
        cargoAmount = Mathf.Max(0, replicatedCargoAmount);
        assignedStation = replicatedAssignedStation;
        oneTimeDelivery = replicatedOneTimeDelivery;
        assignedConstructionSite = replicatedConstructionSite;
        targetDeposit = null;
        attackTarget = null;
    }

    public void CancelAssignmentForMoveOrder() => CancelActiveOrderPreservingCargo();

    public void CancelActiveOrderPreservingCargo() => ClearActiveOrderFieldsPreservingCargo();

    private void ClearActiveOrderFieldsPreservingCargo()
    {
        UnsubscribeFromStation();
        ClearConstructionAssignment();
        assignedStation = null;
        stationAfterUnload = null;
        targetDeposit = null;
        oneTimeDelivery = false;
        attackTarget = null;
        state = WorkerState.Idle;
        gatherUnitTimer = 0f;
        unloadTimer = 0f;
    }

    private void TickMovingToDeposit()
    {
        if (!IsAssignedStationStanding()) { HandleStationLost(); return; }
        if (targetDeposit == null || !GodotObject.IsInstanceValid(targetDeposit) || targetDeposit.IsDepleted)
        {
            TryRecoverAfterDepositUnavailable();
            return;
        }

        Robot? owner = OwnerRobot;
        if (owner == null || owner.Mover == null)
        {
            return;
        }

        float reach = InteractionReach;
        if (WorkerOrderPlanner.IsWithinReach(owner, targetDeposit.GetClosestEdgePoint(WorkerOrderPlanner.GetRobotWorldPosition(owner)), reach))
        {
            owner.Mover.Stop();
            state = WorkerState.Gathering;
            gatherUnitTimer = 0f;
            return;
        }

        if (!owner.Mover.IsMoving && repathCooldown <= 0f)
        {
            repathCooldown = 0.35f;
            if (RobotCommandService.TryFindInteractionPoint(owner.Mover, targetDeposit, reach, out Vector3 point, out Vector3[]? path))
            {
                owner.Mover.TryMoveToValidated(point, path, 0.25f);
            }
            else
            {
                TryRecoverAfterDepositUnavailable();
            }
        }
    }

    private void TickGathering(float deltaTime, MatchController? controller)
    {
        if (!IsAssignedStationStanding()) { HandleStationLost(); return; }
        if (targetDeposit == null || !GodotObject.IsInstanceValid(targetDeposit) || targetDeposit.IsDepleted)
        {
            TryRecoverAfterDepositUnavailable();
            return;
        }

        int capacity = WorkerOrderPlanner.GetCarryCapacity(controller);
        float fillSeconds = WorkerOrderPlanner.GetFillSeconds(controller);
        float secondsPerUnit = fillSeconds / capacity;

        // Never discard mismatched cargo; stop and keep cargo intact.
        if (cargoAmount > 0 && cargoType != targetDeposit.ResourceType)
        {
            HandleStationLost();
            return;
        }

        if (deltaTime > 0f)
        {
            gatherUnitTimer += deltaTime;
        }

        while (gatherUnitTimer >= secondsPerUnit && cargoAmount < capacity && !targetDeposit.IsDepleted)
        {
            gatherUnitTimer -= secondsPerUnit;
            int extracted = targetDeposit.Extract(1);
            if (extracted <= 0)
            {
                break;
            }

            cargoType = targetDeposit.ResourceType;
            cargoAmount += extracted;
        }

        if (cargoAmount >= capacity)
        {
            StartMovingToStation();
            return;
        }

        if (targetDeposit.IsDepleted)
        {
            if (cargoAmount > 0)
            {
                StartMovingToStation();
            }
            else
            {
                TryMoveToNextDepositOrIdle();
            }
        }
    }

    private void TickMovingToStation()
    {
        if (!IsAssignedStationStanding()) { HandleStationLost(); return; }

        Robot? owner = OwnerRobot;
        if (owner == null || owner.Mover == null)
        {
            return;
        }

        float reach = InteractionReach;
        if (WorkerOrderPlanner.IsWithinReach(owner, assignedStation!.GetClosestEdgePoint(WorkerOrderPlanner.GetRobotWorldPosition(owner)), reach))
        {
            owner.Mover.Stop();
            state = WorkerState.Unloading;
            unloadTimer = 0f;
            return;
        }

        if (!owner.Mover.IsMoving && repathCooldown <= 0f)
        {
            repathCooldown = 0.35f;
            if (RobotCommandService.TryFindInteractionPoint(owner.Mover, assignedStation, reach, out Vector3 point, out Vector3[]? path))
            {
                owner.Mover.TryMoveToValidated(point, path, 0.25f);
            }
            else if (oneTimeDelivery || stationAfterUnload != null)
            {
                HandleStationLost();
            }
            else
            {
                owner.Mover.Stop();
                state = WorkerState.Idle;
            }
        }
    }

    private void TickUnloading(float deltaTime, MatchController? controller)
    {
        if (!IsAssignedStationStanding()) { HandleStationLost(); return; }

        // A Station being Deconstructed takes no deliveries: the Worker waits at it with its cargo.
        if (assignedStation!.IsDeconstructing)
        {
            return;
        }

        MatchController? activeMatch = controller ?? MatchController.FindFor(this);
        float unloadSeconds = WorkerOrderPlanner.GetUnloadSeconds(activeMatch);

        if (deltaTime > 0f)
        {
            unloadTimer += deltaTime;
        }

        if (unloadTimer < unloadSeconds)
        {
            return;
        }

        Robot? owner = OwnerRobot;
        if (owner != null
            && cargoAmount > 0
            && assignedStation!.TryGetStationResourceType(out RawResourceType stationResourceType)
            && cargoType == stationResourceType
            && activeMatch != null)
        {
            activeMatch.GetStockpile(owner.Side).Add(cargoType.ToGoodType(), cargoAmount);
            if (owner.Side == activeMatch.ControlledSide)
            {
                NexusClashAudio.PlayCue(this, AudioCue.Gather);
            }
            cargoAmount = 0;
        }

        unloadTimer = 0f;
        if (oneTimeDelivery)
        {
            ClearActiveOrderFieldsPreservingCargo();
            OwnerRobot?.Mover?.Stop();
            return;
        }

        if (stationAfterUnload != null)
        {
            Building nextStation = stationAfterUnload;
            stationAfterUnload = null;
            if (HasCargo || !GodotObject.IsInstanceValid(nextStation) || !nextStation.IsOperational)
            {
                HandleStationLost();
                return;
            }
            SetAssignedStation(nextStation);
        }

        TryMoveToNextDepositOrIdle();
    }

    private void BeginStationTrip(Building? station, MoveToTarget mover, bool alreadyInReach, Vector3 point, Vector3[]? path)
    {
        SetAssignedStation(station);
        state = alreadyInReach ? WorkerState.Unloading : WorkerState.MovingToStation;
        if (alreadyInReach)
        {
            mover.Stop();
        }
        else
        {
            mover.TryMoveToValidated(point, path, 0.25f);
        }
    }

    private void StartMovingToStation()
    {
        if (!IsAssignedStationStanding()) { HandleStationLost(); return; }

        Robot? owner = OwnerRobot;
        if (owner == null || owner.Mover == null)
        {
            return;
        }

        if (RobotCommandService.TryFindInteractionPoint(owner.Mover, assignedStation, InteractionReach, out Vector3 point, out Vector3[]? path))
        {
            state = WorkerState.MovingToStation;
            owner.Mover.TryMoveToValidated(point, path, 0.25f);
        }
        else
        {
            owner.Mover.Stop();
            state = WorkerState.Idle;
        }
    }

    private void TryRecoverAfterDepositUnavailable()
    {
        if (assignedStation != null
            && assignedStation.TryGetStationResourceType(out RawResourceType stationResourceType)
            && cargoAmount > 0
            && cargoType == stationResourceType)
        {
            StartMovingToStation();
            return;
        }

        TryMoveToNextDepositOrIdle();
    }

    private void TryMoveToNextDepositOrIdle()
    {
        if (!IsAssignedStationStanding()
            || !assignedStation!.TryGetStationResourceType(out RawResourceType stationResourceType))
        {
            HandleStationLost();
            return;
        }

        Robot? owner = OwnerRobot;
        if (owner == null || owner.Mover == null)
        {
            return;
        }

        if (WorkerOrderPlanner.TryFindReachableDeposit(owner, assignedStation, stationResourceType, out Deposit? deposit, out Vector3 point, out Vector3[]? path))
        {
            targetDeposit = deposit;
            state = WorkerState.MovingToDeposit;
            owner.Mover.TryMoveToValidated(point, path, 0.25f);
        }
        else
        {
            targetDeposit = null;
            state = WorkerState.Idle;
            owner.Mover.Stop();
        }
    }

    /// <summary>
    /// The assigned Station still stands: finished and not yet removed. A Station being
    /// Deconstructed still stands, so its Workers keep it until it is gone.
    /// </summary>
    private bool IsAssignedStationStanding() =>
        assignedStation != null && GodotObject.IsInstanceValid(assignedStation)
        && (assignedStation.IsOperational || assignedStation.IsDeconstructing);

    private void SetAssignedStation(Building? station)
    {
        if (assignedStation == station)
        {
            return;
        }

        UnsubscribeFromStation();
        assignedStation = station;
        if (assignedStation != null)
        {
            assignedStation.Destroyed += OnAssignedStationDestroyed;
        }
    }

    private void UnsubscribeFromStation()
    {
        if (assignedStation != null && GodotObject.IsInstanceValid(assignedStation))
        {
            assignedStation.Destroyed -= OnAssignedStationDestroyed;
        }
    }

    private void OnAssignedStationDestroyed(Building destroyedStation)
    {
        if (destroyedStation == assignedStation)
        {
            HandleStationLost();
        }
    }

    private void HandleStationLost()
    {
        ClearActiveOrderFieldsPreservingCargo();
        OwnerRobot?.Mover?.Stop();
    }

    private void TickMovingToConstructionSite()
    {
        if (!WorkerOrderPlanner.TickConstructionMoveStep(OwnerRobot, assignedConstructionSite, ref state, ref repathCooldown))
        {
            HandleConstructionEnded();
        }
    }

    private void TickBuilding()
    {
        if (assignedConstructionSite == null || !GodotObject.IsInstanceValid(assignedConstructionSite)
            || !assignedConstructionSite.IsAlive || !assignedConstructionSite.IsUnderConstruction)
        {
            HandleConstructionEnded();
            return;
        }

        Robot? owner = OwnerRobot;
        if (owner != null && !WorkerOrderPlanner.IsWithinReach(owner, assignedConstructionSite.GetClosestEdgePoint(WorkerOrderPlanner.GetRobotWorldPosition(owner)), InteractionReach))
        {
            state = WorkerState.MovingToConstructionSite;
            repathCooldown = 0f;
            TickMovingToConstructionSite();
        }
    }

    private void SetAssignedConstructionSite(Building? site)
    {
        if (assignedConstructionSite == site) { site?.RegisterBuilder(this); return; }

        ClearConstructionAssignment();
        assignedConstructionSite = site;
        if (assignedConstructionSite != null)
        {
            assignedConstructionSite.Destroyed += OnAssignedConstructionSiteEnded;
            assignedConstructionSite.ConstructionCompleted += OnAssignedConstructionSiteEnded;
            assignedConstructionSite.RegisterBuilder(this);
        }
    }

    private void ClearConstructionAssignment()
    {
        if (assignedConstructionSite != null && GodotObject.IsInstanceValid(assignedConstructionSite))
        {
            assignedConstructionSite.Destroyed -= OnAssignedConstructionSiteEnded;
            assignedConstructionSite.ConstructionCompleted -= OnAssignedConstructionSiteEnded;
            assignedConstructionSite.UnregisterBuilder(this);
        }
        assignedConstructionSite = null;
    }

    private void OnAssignedConstructionSiteEnded(Building site)
    {
        if (site == assignedConstructionSite)
        {
            HandleConstructionEnded();
        }
    }

    private void HandleConstructionEnded()
    {
        ClearConstructionAssignment();
        state = WorkerState.Idle;
        OwnerRobot?.Mover?.Stop();
    }

    private void TickAttacking(MatchController? controller)
    {
        if (!WorkerOrderPlanner.TickAttackStep(OwnerRobot, attackTarget, controller, ref meleeCooldown, ref repathCooldown))
        {
            EndAttackIdle();
        }
    }

    private void EndAttackIdle()
    {
        attackTarget = null;
        state = WorkerState.Idle;
        OwnerRobot?.Mover?.Stop();
    }
}
