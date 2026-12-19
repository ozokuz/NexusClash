using Godot;
using NexusClash.App;
using NexusClash.Data;
using NexusClash.Entities.Buildings;
using NexusClash.Entities.Deposits;
using NexusClash.Match;
using NexusClash.Simulation;
using NexusClash.Simulation.Matches;
using NexusClash.Simulation.Robots;
using NexusClash.Simulation.Views;


namespace NexusClash.Entities.Robots.Worker;

/// <summary>
/// The view of a Worker Robot's orders: the match runs its Station assignment, Deposit trips,
/// unloading, construction work and melee attacks (<see cref="WorkerJob"/>); this node reads them
/// back as nodes, forwards orders, and holds what a LAN Guest's match view shows of the Host's Worker.
/// </summary>
public sealed partial class WorkerBehavior : Node
{
    public static float InteractionReach => WorkerOrderPlanner.GetInteractionReach();

    [Export] private Robot _robot = null!;

    private WorkerState _shownState = WorkerState.Idle;
    private RawResourceType _shownCargoType = RawResourceType.Wood;
    private int _shownCargoAmount;
    private bool _shownOneTimeDelivery;
    private Building? _shownStation;
    private Building? _shownConstructionSite;

    private int _lastSyncedCargo;
    private WorkerState _lastSyncedState = WorkerState.Idle;

    internal Robot? OwnerRobot => _robot;

    private WorkerJob? Job => OwnerRobot != null && !OwnerRobot.IsRemoteView ? OwnerRobot.SimulationState?.Worker : null;

    private MatchController? Controller => MatchController.FindFor(OwnerRobot ?? (Node)this);

    public WorkerState State => Job?.State ?? _shownState;
    public Building? AssignedStation => Job is WorkerJob job ? ResolveBuilding(job.Station) : _shownStation;
    public Building? AssignedConstructionSite => Job is WorkerJob job ? ResolveBuilding(job.ConstructionSite) : _shownConstructionSite;
    public Deposit? TargetDeposit => Job is WorkerJob job ? ResolveDeposit(job.Deposit) : null;
    public SideEntity? AttackTarget => Job is WorkerJob job ? ResolveEntity(job.AttackTarget) : null;
    public float MeleeCooldown => Job?.MeleeCooldown ?? 0f;
    public RawResourceType CargoType => Job?.CargoType ?? _shownCargoType;
    public int CargoAmount => Job?.CargoAmount ?? _shownCargoAmount;
    public bool HasCargo => CargoAmount > 0;
    public bool IsOneTimeDelivery => Job?.IsOneTimeDelivery ?? _shownOneTimeDelivery;

    public bool IsActivelyBuilding(Building? site)
    {
        return site != null && GodotObject.IsInstanceValid(site) && site.IsBound
            && OwnerRobot is Robot owner && owner.IsBound
            && owner.Simulation!.IsActivelyBuilding(owner.Id, site.Id);
    }

    public int CarryCapacity => WorkerOrderPlanner.GetCarryCapacity(Controller);
    public int MeleeDamage => WorkerOrderPlanner.GetMeleeDamage(Controller);
    public float MeleeInterval => WorkerOrderPlanner.GetMeleeInterval(Controller);
    public float MeleeRange => WorkerOrderPlanner.GetMeleeRange(Controller);

    public string ActivityLabel => WorkerOrderPlanner.FormatActivityLabel(
        State, TargetDeposit, AssignedStation, IsOneTimeDelivery, CargoType, AssignedConstructionSite, AttackTarget, OwnerRobot);

    /// <summary>Runs this Worker's step of the match alone, <paramref name="deltaTime"/> long (tests and staging).</summary>
    public void TickWorker(float deltaTime, MatchController? match = null)
    {
        Robot? owner = OwnerRobot;
        if (owner == null || !owner.IsAlive || owner.IsRemoteView || !owner.IsBound)
        {
            return;
        }

        MatchController? controller = match ?? Controller;
        bool ended = controller != null && controller.HasMatchEnded;
        owner.AdoptStagedPose();
        owner.Simulation!.TickWorker(owner.Id, ended, Mathf.Max(0f, deltaTime));
        controller?.PlayTickEvents();

        if (owner.SimulationState is RobotState state)
        {
            owner.SyncView(state);
        }
    }

    /// <summary>Plays the delivery cue when the match unloaded this Worker's cargo since the last redraw.</summary>
    internal void ObserveSync(RobotState state)
    {
        WorkerJob? job = state.Worker;
        if (job == null)
        {
            return;
        }

        if (_lastSyncedCargo > 0 && job.CargoAmount == 0 && _lastSyncedState == WorkerState.Unloading)
        {
            MatchController? controller = Controller;
            if (controller != null && state.Side == controller.ControlledSide)
            {
                NexusClashAudio.PlayCue(this, AudioCue.Gather);
            }
        }

        _lastSyncedCargo = job.CargoAmount;
        _lastSyncedState = job.State;
    }

    public bool TryAssignToStation(Building? station, out string failureReason)
    {
        if (!TryResolveOrder(station, requireCargo: false, out Robot? owner, out failureReason))
        {
            return false;
        }

        return Accept(owner!.Simulation!.AssignWorker(owner.Id, station!.Id), station, requireCargo: false, out failureReason);
    }

    public bool TryAssignToConstructionSite(Building? site, out string failureReason)
    {
        Robot? owner = OwnerRobot;
        if (owner == null || owner.Worker == null || !owner.IsBound)
        {
            failureReason = "Only Workers can build";
            return false;
        }

        if (site == null || !GodotObject.IsInstanceValid(site) || !site.IsBound)
        {
            failureReason = "Invalid Construction site";
            return false;
        }

        owner.AdoptStagedPose();
        return Accept(owner.Simulation!.Build(owner.Id, site.Id), site, requireCargo: false, out failureReason);
    }

    public bool TryDeliverCargo(Building? station, out string failureReason)
    {
        if (!TryResolveOrder(station, requireCargo: true, out Robot? owner, out failureReason))
        {
            return false;
        }

        return Accept(owner!.Simulation!.DeliverCargo(owner.Id, station!.Id), station, requireCargo: true, out failureReason);
    }

    public bool TryIssueAttackOrder(SideEntity? target, out string failureReason, MatchController? match = null)
    {
        Robot? owner = OwnerRobot;
        if (owner == null || owner.Worker == null || !owner.IsBound)
        {
            failureReason = "Only Workers can perform melee attacks";
            return false;
        }

        MatchController? controller = match ?? Controller;
        if (target == null || !GodotObject.IsInstanceValid(target) || !target.IsAlive)
        {
            failureReason = controller != null && controller.HasMatchEnded ? "Match has ended" : "Invalid target";
            return false;
        }

        owner.AdoptStagedPose();
        WorkerOrderRejection rejection = owner.Simulation!.WorkerAttack(
            owner.Id, new EntityId(target.NetId), controller != null && controller.HasMatchEnded);
        return Accept(rejection, null, requireCargo: false, out failureReason);
    }

    /// <summary>Shows the job and cargo of a LAN Guest's view of the Host's Worker.</summary>
    internal void ShowView(RobotDetail detail)
    {
        _shownState = detail.WorkerState ?? WorkerState.Idle;
        _shownCargoType = detail.Cargo;
        _shownCargoAmount = Mathf.Max(0, detail.CargoAmount);
        _shownStation = null;
        _shownOneTimeDelivery = false;
        _shownConstructionSite = null;
    }

    /// <summary>
    /// Stages this Worker for tests and screenshots: a Worker the match runs takes only the cargo
    /// (its Order stays the match's); one outside a match also shows <paramref name="state"/> and its station.
    /// </summary>
    public void Stage(WorkerState state, RawResourceType cargo, int amount, Building? station = null, bool oneTimeDelivery = false)
    {
        if (OwnerRobot is Robot owner && owner.IsBound && !owner.IsRemoteView)
        {
            owner.Simulation!.SetWorkerCargo(owner.Id, cargo, amount);
            return;
        }

        _shownState = state;
        _shownCargoType = cargo;
        _shownCargoAmount = Mathf.Max(0, amount);
        _shownStation = station;
        _shownOneTimeDelivery = oneTimeDelivery;
    }

    public void CancelAssignmentForMoveOrder() => CancelActiveOrderPreservingCargo();

    public void CancelActiveOrderPreservingCargo()
    {
        Robot? owner = OwnerRobot;
        if (owner != null && owner.IsBound && !owner.IsRemoteView)
        {
            owner.Simulation!.CancelWorkerOrder(owner.Id);
        }
    }

    private bool TryResolveOrder(Building? station, bool requireCargo, out Robot? owner, out string failureReason)
    {
        owner = OwnerRobot;
        failureReason = string.Empty;
        if (owner == null || owner.Worker == null || !owner.IsBound)
        {
            failureReason = requireCargo ? "Only Workers can deliver cargo" : "Only Workers can be assigned";
            return false;
        }

        if (station == null || !GodotObject.IsInstanceValid(station) || !station.IsBound)
        {
            failureReason = "Invalid Resource Station";
            return false;
        }

        owner.AdoptStagedPose();
        return true;
    }

    private bool Accept(WorkerOrderRejection rejection, Building? building, bool requireCargo, out string failureReason)
    {
        failureReason = rejection == WorkerOrderRejection.None ? string.Empty : Describe(rejection, building, requireCargo);
        if (rejection == WorkerOrderRejection.None && OwnerRobot?.SimulationState is RobotState state)
        {
            OwnerRobot.SyncView(state);
        }

        return rejection == WorkerOrderRejection.None;
    }

    private string Describe(WorkerOrderRejection rejection, Building? building, bool requireCargo)
    {
        RawResourceType stationGood = RawResourceType.Wood;
        if (building != null && building.IsBound)
        {
            OwnerRobot!.Simulation!.TryGetStationGood(building.Id, out stationGood);
        }

        return rejection switch
        {
            WorkerOrderRejection.NotAWorker => requireCargo ? "Only Workers can deliver cargo" : "Only Workers can be assigned",
            WorkerOrderRejection.InvalidStation => "Invalid Resource Station",
            WorkerOrderRejection.EnemyStation => requireCargo ? "Cannot deliver to enemy building" : "Cannot assign to enemy building",
            WorkerOrderRejection.NotAStation => "Not a Resource Station",
            WorkerOrderRejection.StationUnderConstruction => "Station under construction",
            WorkerOrderRejection.NoCargo => $"No {stationGood} cargo to deliver",
            WorkerOrderRejection.CargoMismatch => $"Cargo does not match {building?.DisplayName}",
            WorkerOrderRejection.StationUnreachable => "Station unreachable",
            WorkerOrderRejection.NoCargoStation => $"No reachable {CargoType} Station for cargo",
            WorkerOrderRejection.NoReachableDeposit => "No reachable Deposit in range",
            WorkerOrderRejection.InvalidConstructionSite => "Invalid Construction site",
            WorkerOrderRejection.EnemyConstructionSite => "Cannot build enemy building",
            WorkerOrderRejection.AlreadyComplete => "Building already complete",
            WorkerOrderRejection.ConstructionSiteUnreachable => "Construction site unreachable",
            WorkerOrderRejection.MatchEnded => "Match has ended",
            WorkerOrderRejection.InvalidTarget => "Invalid target",
            WorkerOrderRejection.FriendlyTarget => "Cannot attack friendly entity",
            WorkerOrderRejection.TargetNotVisible => "Target not visible",
            WorkerOrderRejection.TargetUnreachable => "Target unreachable",
            _ => rejection.ToString()
        };
    }

    private Building? ResolveBuilding(EntityId id)
    {
        return !id.IsNone && Controller is MatchController controller
            && controller.TryGetBuildingByNetId(id.Value, out Building? building) && building != null && GodotObject.IsInstanceValid(building)
            ? building
            : null;
    }

    private Deposit? ResolveDeposit(EntityId id)
    {
        return !id.IsNone && Controller is MatchController controller
            && controller.TryGetDepositByNetId(id.Value, out Deposit? deposit) && deposit != null && GodotObject.IsInstanceValid(deposit)
            ? deposit
            : null;
    }

    private SideEntity? ResolveEntity(EntityId id)
    {
        return !id.IsNone && Controller is MatchController controller
            && controller.TryGetEntityByNetId(id.Value, out SideEntity? entity) && entity != null && GodotObject.IsInstanceValid(entity)
            ? entity
            : null;
    }
}
