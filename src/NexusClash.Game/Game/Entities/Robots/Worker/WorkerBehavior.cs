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

    /// <summary>Plays the delivery cue when the match unloaded this Worker's cargo since the last redraw.</summary>
    internal void ObserveSync(SideId side, RobotDetail? detail)
    {
        if (detail?.WorkerState is not WorkerState state)
        {
            return;
        }

        if (_lastSyncedCargo > 0 && detail.CargoAmount == 0 && _lastSyncedState == WorkerState.Unloading)
        {
            MatchController? controller = Controller;
            if (controller != null && side == controller.ControlledSide)
            {
                NexusClashAudio.PlayCue(this, AudioCue.Gather);
            }
        }

        _lastSyncedCargo = detail.CargoAmount;
        _lastSyncedState = state;
    }

    /// <summary>Shows <paramref name="state"/> and cargo on a Worker node outside any match (screenshot previews).</summary>
    internal void ShowUnbound(WorkerState state, RawResourceType cargo, int amount)
    {
        _shownState = state;
        _shownCargoType = cargo;
        _shownCargoAmount = Mathf.Max(0, amount);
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

    private Building? ResolveBuilding(EntityId id)
    {
        return !id.IsNone && Controller is MatchController controller
            && controller.TryGetBuilding(id, out Building? building) && building != null && GodotObject.IsInstanceValid(building)
            ? building
            : null;
    }

    private Deposit? ResolveDeposit(EntityId id)
    {
        return !id.IsNone && Controller is MatchController controller
            && controller.TryGetDeposit(id, out Deposit? deposit) && deposit != null && GodotObject.IsInstanceValid(deposit)
            ? deposit
            : null;
    }

    private SideEntity? ResolveEntity(EntityId id)
    {
        return !id.IsNone && Controller is MatchController controller
            && controller.TryGetEntity(id, out SideEntity? entity) && entity != null && GodotObject.IsInstanceValid(entity)
            ? entity
            : null;
    }
}
