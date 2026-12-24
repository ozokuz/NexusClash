using Godot;
using NexusClash.App;
using NexusClash.Data;
using NexusClash.Entities.Buildings;
using NexusClash.Entities.Deposits;
using NexusClash.Match;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation;
using NexusClash.Simulation.Matches;
using NexusClash.Simulation.Robots;
using NexusClash.Simulation.Views;

namespace NexusClash.Entities.Robots.Worker;

/// <summary>
/// The view of a Worker Robot's orders: the match runs its Station assignment, Deposit trips,
/// unloading, construction work and melee attacks; this node reads them back from the local
/// viewer's match view (<see cref="RobotDetail"/>) as nodes, on a Host, a Guest and in a Replay alike.
/// </summary>
public sealed partial class WorkerBehavior : Node
{
    public static float InteractionReach => WorkerOrderPlanner.GetInteractionReach();

    [Export] private Robot _robot = null!;

    private WorkerState _unboundState = WorkerState.Idle;
    private DefinitionId? _unboundCargoType;
    private int _unboundCargoAmount;

    private int _lastSyncedCargo;
    private WorkerState _lastSyncedState = WorkerState.Idle;

    internal Robot? OwnerRobot => _robot;

    /// <summary>The Worker as the match view shows it; null outside a match or to another Team.</summary>
    private RobotDetail? Shown => OwnerRobot?.ShownDetail is { WorkerState: not null } detail ? detail : null;

    private MatchController? Controller => MatchController.FindFor(OwnerRobot ?? (Node)this);

    public WorkerState State => Shown?.WorkerState ?? _unboundState;
    public Building? AssignedStation => Shown is RobotDetail detail ? ResolveBuilding(detail.Targets.Station) : null;
    public Building? AssignedConstructionSite => Shown is RobotDetail detail ? ResolveBuilding(detail.Targets.ConstructionSite) : null;
    public Deposit? TargetDeposit => Shown is RobotDetail detail ? ResolveDeposit(detail.Targets.Deposit) : null;
    public SideEntity? AttackTarget => Shown is RobotDetail detail ? ResolveEntity(detail.Targets.Attack) : null;
    /// <summary>The Good last carried; null before the first cargo.</summary>
    public DefinitionId? CargoType => Shown?.Cargo ?? _unboundCargoType;
    public int CargoAmount => Shown?.CargoAmount ?? _unboundCargoAmount;
    public bool HasCargo => CargoAmount > 0;
    public bool IsOneTimeDelivery => Shown?.IsOneTimeDelivery ?? false;

    /// <summary>True while this Worker stands in reach of <paramref name="site"/> and builds it.</summary>
    public bool IsActivelyBuilding(Building? site)
    {
        return site != null && GodotObject.IsInstanceValid(site) && Shown is RobotDetail detail
            && detail.IsBuildingInReach && detail.Targets.ConstructionSite == site.Id;
    }

    public int CarryCapacity => WorkerOrderPlanner.GetCarryCapacity(Controller);
    public int MeleeDamage => WorkerOrderPlanner.GetMeleeDamage(Controller);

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
    internal void ShowUnbound(WorkerState state, DefinitionId cargo, int amount)
    {
        _unboundState = state;
        _unboundCargoType = cargo;
        _unboundCargoAmount = Mathf.Max(0, amount);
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
