using Godot;
using NexusClash.App;
using NexusClash.Data;
using NexusClash.Entities.Buildings;
using NexusClash.Entities.Deposits;
using NexusClash.Match;
using NexusClash.Simulation;
using NexusClash.Systems.Orders;
using NexusClash.Simulation.Goods;
using NexusClash.Systems.Goods;

namespace NexusClash.Entities.Robots.Worker;

/// <summary>
/// Drives a Worker Robot's Resource Station assignment, Deposit trips,
/// finite extraction, unloading, cargo retention when a Station is destroyed,
/// construction site work, and explicit melee attacks.
/// </summary>
public sealed partial class WorkerBehavior : Node
{
    public static float InteractionReach => WorkerOrderPlanner.GetInteractionReach();

    [Export] private Robot _robot = null!;
    private WorkerState _state = WorkerState.Idle;
    private Building? _assignedStation;
    private Building? _stationAfterUnload;
    private Building? _assignedConstructionSite;
    private Deposit? _targetDeposit;
    private SideEntity? _attackTarget;

    private RawResourceType _cargoType = RawResourceType.Wood;
    private int _cargoAmount;
    private bool _oneTimeDelivery;

    private float _gatherUnitTimer;
    private float _unloadTimer;
    private float _meleeCooldown;
    private float _repathCooldown;

    internal Robot? OwnerRobot => _robot;

    public WorkerState State => _state;
    public Building? AssignedStation => _assignedStation;
    public Building? AssignedConstructionSite => _assignedConstructionSite;
    public Deposit? TargetDeposit => _targetDeposit;
    public SideEntity? AttackTarget => _attackTarget;
    public float MeleeCooldown => _meleeCooldown;
    public RawResourceType CargoType => _cargoType;
    public int CargoAmount => _cargoAmount;
    public bool HasCargo => _cargoAmount > 0;
    public bool IsOneTimeDelivery => _oneTimeDelivery;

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

        return _state == WorkerState.Building
            && _assignedConstructionSite == site
            && WorkerOrderPlanner.IsWithinReach(owner, site.GetClosestEdgePoint(WorkerOrderPlanner.GetRobotWorldPosition(owner)), InteractionReach);
    }

    public int CarryCapacity => WorkerOrderPlanner.GetCarryCapacity(MatchController.FindFor(OwnerRobot ?? (Node)this));
    public int MeleeDamage => WorkerOrderPlanner.GetMeleeDamage(MatchController.FindFor(OwnerRobot ?? (Node)this));
    public float MeleeInterval => WorkerOrderPlanner.GetMeleeInterval(MatchController.FindFor(OwnerRobot ?? (Node)this));
    public float MeleeRange => WorkerOrderPlanner.GetMeleeRange(MatchController.FindFor(OwnerRobot ?? (Node)this));

    public string ActivityLabel => WorkerOrderPlanner.FormatActivityLabel(
        _state, _targetDeposit, _assignedStation, _oneTimeDelivery, _cargoType, _assignedConstructionSite, _attackTarget, OwnerRobot);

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
            if (_meleeCooldown > 0f)
            {
                _meleeCooldown = Mathf.Max(0f, _meleeCooldown - deltaTime);
            }

            if (_repathCooldown > 0f)
            {
                _repathCooldown -= deltaTime;
            }
        }

        switch (_state)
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
            owner, station, _cargoAmount, _cargoType, requireCargo: false,
            out RawResourceType stationResourceType, out bool alreadyInReach, out Vector3 stationPoint, out Vector3[]? stationPath, out failureReason))
        {
            return false;
        }

        MoveToTarget mover = owner!.Mover!;

        if (HasCargo)
        {
            Building? cargoStation = station;
            if (_cargoType != stationResourceType && !WorkerOrderPlanner.TryFindClosestCargoStation(
                owner!, mover, _cargoType, out cargoStation, out alreadyInReach, out stationPoint, out stationPath))
            {
                failureReason = $"No reachable {_cargoType} Station for cargo";
                return false;
            }

            ClearActiveOrderFieldsPreservingCargo();
            _stationAfterUnload = cargoStation == station ? null : station;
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
        _targetDeposit = deposit;
        _state = WorkerState.MovingToDeposit;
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
            _state = WorkerState.Building;
        }
        else
        {
            _state = WorkerState.MovingToConstructionSite;
            mover.TryMoveToValidated(sitePoint, sitePath, 0.25f);
        }

        return true;
    }

    public bool TryDeliverCargo(Building? station, out string failureReason)
    {
        Robot? owner = OwnerRobot;
        if (!WorkerOrderPlanner.TryValidateStationOrder(
            owner, station, _cargoAmount, _cargoType, requireCargo: true,
            out _, out bool alreadyInReach, out Vector3 stationPoint, out Vector3[]? stationPath, out failureReason))
        {
            return false;
        }

        MoveToTarget mover = owner!.Mover!;
        ClearActiveOrderFieldsPreservingCargo();
        _oneTimeDelivery = true;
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
        _attackTarget = target;
        _state = WorkerState.Attacking;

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
        _state = replicatedState;
        _cargoType = replicatedCargoType;
        _cargoAmount = Mathf.Max(0, replicatedCargoAmount);
        _assignedStation = replicatedAssignedStation;
        _oneTimeDelivery = replicatedOneTimeDelivery;
        _assignedConstructionSite = replicatedConstructionSite;
        _targetDeposit = null;
        _attackTarget = null;
    }

    public void CancelAssignmentForMoveOrder() => CancelActiveOrderPreservingCargo();

    public void CancelActiveOrderPreservingCargo() => ClearActiveOrderFieldsPreservingCargo();

    private void ClearActiveOrderFieldsPreservingCargo()
    {
        UnsubscribeFromStation();
        ClearConstructionAssignment();
        _assignedStation = null;
        _stationAfterUnload = null;
        _targetDeposit = null;
        _oneTimeDelivery = false;
        _attackTarget = null;
        _state = WorkerState.Idle;
        _gatherUnitTimer = 0f;
        _unloadTimer = 0f;
    }

    private void TickMovingToDeposit()
    {
        if (!IsAssignedStationStanding()) { HandleStationLost(); return; }
        if (_targetDeposit == null || !GodotObject.IsInstanceValid(_targetDeposit) || _targetDeposit.IsDepleted)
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
        if (WorkerOrderPlanner.IsWithinReach(owner, _targetDeposit.GetClosestEdgePoint(WorkerOrderPlanner.GetRobotWorldPosition(owner)), reach))
        {
            owner.Mover.Stop();
            _state = WorkerState.Gathering;
            _gatherUnitTimer = 0f;
            return;
        }

        if (!owner.Mover.IsMoving && _repathCooldown <= 0f)
        {
            _repathCooldown = 0.35f;
            if (RobotCommandService.TryFindInteractionPoint(owner.Mover, _targetDeposit, reach, out Vector3 point, out Vector3[]? path))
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
        if (_targetDeposit == null || !GodotObject.IsInstanceValid(_targetDeposit) || _targetDeposit.IsDepleted)
        {
            TryRecoverAfterDepositUnavailable();
            return;
        }

        int capacity = WorkerOrderPlanner.GetCarryCapacity(controller);
        float fillSeconds = WorkerOrderPlanner.GetFillSeconds(controller);
        float secondsPerUnit = fillSeconds / capacity;

        // Never discard mismatched cargo; stop and keep cargo intact.
        if (_cargoAmount > 0 && _cargoType != _targetDeposit.ResourceType)
        {
            HandleStationLost();
            return;
        }

        if (deltaTime > 0f)
        {
            _gatherUnitTimer += deltaTime;
        }

        while (_gatherUnitTimer >= secondsPerUnit && _cargoAmount < capacity && !_targetDeposit.IsDepleted)
        {
            _gatherUnitTimer -= secondsPerUnit;
            int extracted = _targetDeposit.Extract(1);
            if (extracted <= 0)
            {
                break;
            }

            _cargoType = _targetDeposit.ResourceType;
            _cargoAmount += extracted;
        }

        if (_cargoAmount >= capacity)
        {
            StartMovingToStation();
            return;
        }

        if (_targetDeposit.IsDepleted)
        {
            if (_cargoAmount > 0)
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
        if (WorkerOrderPlanner.IsWithinReach(owner, _assignedStation!.GetClosestEdgePoint(WorkerOrderPlanner.GetRobotWorldPosition(owner)), reach))
        {
            owner.Mover.Stop();
            _state = WorkerState.Unloading;
            _unloadTimer = 0f;
            return;
        }

        if (!owner.Mover.IsMoving && _repathCooldown <= 0f)
        {
            _repathCooldown = 0.35f;
            if (RobotCommandService.TryFindInteractionPoint(owner.Mover, _assignedStation, reach, out Vector3 point, out Vector3[]? path))
            {
                owner.Mover.TryMoveToValidated(point, path, 0.25f);
            }
            else if (_oneTimeDelivery || _stationAfterUnload != null)
            {
                HandleStationLost();
            }
            else
            {
                owner.Mover.Stop();
                _state = WorkerState.Idle;
            }
        }
    }

    private void TickUnloading(float deltaTime, MatchController? controller)
    {
        if (!IsAssignedStationStanding()) { HandleStationLost(); return; }

        // A Station being Deconstructed takes no deliveries: the Worker waits at it with its cargo.
        if (_assignedStation!.IsDeconstructing)
        {
            return;
        }

        MatchController? activeMatch = controller ?? MatchController.FindFor(this);
        float unloadSeconds = WorkerOrderPlanner.GetUnloadSeconds(activeMatch);

        if (deltaTime > 0f)
        {
            _unloadTimer += deltaTime;
        }

        if (_unloadTimer < unloadSeconds)
        {
            return;
        }

        Robot? owner = OwnerRobot;
        if (owner != null
            && _cargoAmount > 0
            && _assignedStation!.TryGetStationResourceType(out RawResourceType stationResourceType)
            && _cargoType == stationResourceType
            && activeMatch != null)
        {
            activeMatch.Goods.Deposit(owner.Side, GoodsContexts.At(_assignedStation), _cargoType.ToGoodType(), _cargoAmount);
            if (owner.Side == activeMatch.ControlledSide)
            {
                NexusClashAudio.PlayCue(this, AudioCue.Gather);
            }
            _cargoAmount = 0;
        }

        _unloadTimer = 0f;
        if (_oneTimeDelivery)
        {
            ClearActiveOrderFieldsPreservingCargo();
            OwnerRobot?.Mover?.Stop();
            return;
        }

        if (_stationAfterUnload != null)
        {
            Building nextStation = _stationAfterUnload;
            _stationAfterUnload = null;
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
        _state = alreadyInReach ? WorkerState.Unloading : WorkerState.MovingToStation;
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

        if (RobotCommandService.TryFindInteractionPoint(owner.Mover, _assignedStation, InteractionReach, out Vector3 point, out Vector3[]? path))
        {
            _state = WorkerState.MovingToStation;
            owner.Mover.TryMoveToValidated(point, path, 0.25f);
        }
        else
        {
            owner.Mover.Stop();
            _state = WorkerState.Idle;
        }
    }

    private void TryRecoverAfterDepositUnavailable()
    {
        if (_assignedStation != null
            && _assignedStation.TryGetStationResourceType(out RawResourceType stationResourceType)
            && _cargoAmount > 0
            && _cargoType == stationResourceType)
        {
            StartMovingToStation();
            return;
        }

        TryMoveToNextDepositOrIdle();
    }

    private void TryMoveToNextDepositOrIdle()
    {
        if (!IsAssignedStationStanding()
            || !_assignedStation!.TryGetStationResourceType(out RawResourceType stationResourceType))
        {
            HandleStationLost();
            return;
        }

        Robot? owner = OwnerRobot;
        if (owner == null || owner.Mover == null)
        {
            return;
        }

        if (WorkerOrderPlanner.TryFindReachableDeposit(owner, _assignedStation, stationResourceType, out Deposit? deposit, out Vector3 point, out Vector3[]? path))
        {
            _targetDeposit = deposit;
            _state = WorkerState.MovingToDeposit;
            owner.Mover.TryMoveToValidated(point, path, 0.25f);
        }
        else
        {
            _targetDeposit = null;
            _state = WorkerState.Idle;
            owner.Mover.Stop();
        }
    }

    /// <summary>
    /// The assigned Station still stands: finished and not yet removed. A Station being
    /// Deconstructed still stands, so its Workers keep it until it is gone.
    /// </summary>
    private bool IsAssignedStationStanding() =>
        _assignedStation != null && GodotObject.IsInstanceValid(_assignedStation)
        && (_assignedStation.IsOperational || _assignedStation.IsDeconstructing);

    private void SetAssignedStation(Building? station)
    {
        if (_assignedStation == station)
        {
            return;
        }

        UnsubscribeFromStation();
        _assignedStation = station;
        if (_assignedStation != null)
        {
            _assignedStation.Destroyed += OnAssignedStationDestroyed;
        }
    }

    private void UnsubscribeFromStation()
    {
        if (_assignedStation != null && GodotObject.IsInstanceValid(_assignedStation))
        {
            _assignedStation.Destroyed -= OnAssignedStationDestroyed;
        }
    }

    private void OnAssignedStationDestroyed(Building destroyedStation)
    {
        if (destroyedStation == _assignedStation)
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
        if (!WorkerOrderPlanner.TickConstructionMoveStep(OwnerRobot, _assignedConstructionSite, ref _state, ref _repathCooldown))
        {
            HandleConstructionEnded();
        }
    }

    private void TickBuilding()
    {
        if (_assignedConstructionSite == null || !GodotObject.IsInstanceValid(_assignedConstructionSite)
            || !_assignedConstructionSite.IsAlive || !_assignedConstructionSite.IsUnderConstruction)
        {
            HandleConstructionEnded();
            return;
        }

        Robot? owner = OwnerRobot;
        if (owner != null && !WorkerOrderPlanner.IsWithinReach(owner, _assignedConstructionSite.GetClosestEdgePoint(WorkerOrderPlanner.GetRobotWorldPosition(owner)), InteractionReach))
        {
            _state = WorkerState.MovingToConstructionSite;
            _repathCooldown = 0f;
            TickMovingToConstructionSite();
        }
    }

    private void SetAssignedConstructionSite(Building? site)
    {
        if (_assignedConstructionSite == site) { site?.RegisterBuilder(this); return; }

        ClearConstructionAssignment();
        _assignedConstructionSite = site;
        if (_assignedConstructionSite != null)
        {
            _assignedConstructionSite.Destroyed += OnAssignedConstructionSiteEnded;
            _assignedConstructionSite.ConstructionCompleted += OnAssignedConstructionSiteEnded;
            _assignedConstructionSite.RegisterBuilder(this);
        }
    }

    private void ClearConstructionAssignment()
    {
        if (_assignedConstructionSite != null && GodotObject.IsInstanceValid(_assignedConstructionSite))
        {
            _assignedConstructionSite.Destroyed -= OnAssignedConstructionSiteEnded;
            _assignedConstructionSite.ConstructionCompleted -= OnAssignedConstructionSiteEnded;
            _assignedConstructionSite.UnregisterBuilder(this);
        }
        _assignedConstructionSite = null;
    }

    private void OnAssignedConstructionSiteEnded(Building site)
    {
        if (site == _assignedConstructionSite)
        {
            HandleConstructionEnded();
        }
    }

    private void HandleConstructionEnded()
    {
        ClearConstructionAssignment();
        _state = WorkerState.Idle;
        OwnerRobot?.Mover?.Stop();
    }

    private void TickAttacking(MatchController? controller)
    {
        if (!WorkerOrderPlanner.TickAttackStep(OwnerRobot, _attackTarget, controller, ref _meleeCooldown, ref _repathCooldown))
        {
            EndAttackIdle();
        }
    }

    private void EndAttackIdle()
    {
        _attackTarget = null;
        _state = WorkerState.Idle;
        OwnerRobot?.Mover?.Stop();
    }
}
