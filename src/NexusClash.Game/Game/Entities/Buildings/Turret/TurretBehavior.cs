using Godot;
using NexusClash.Entities.Robots;
using NexusClash.Match;
using NexusClash.Simulation.Buildings;
using NexusClash.Simulation.Combat;
using NexusClash.Systems.Goods;

namespace NexusClash.Entities.Buildings.Turret;

/// <summary>
/// The Turret part of a building view: it reads the match's <see cref="TurretState"/>, turns the
/// Turret head towards its target and shows its status. The match fires the Turret in its
/// building's slot of the Side phase, 1 Ammo per shot from the Side's Goods.
/// </summary>
public sealed partial class TurretBehavior : Node
{
    [Export] private Node3D? _turretHead;
    [Export] private Building? _building;

    public Building? Building => _building ??= GetParentOrNull<Building>();

    private TurretState? Bound => Building?.SimulationState?.Turret;

    public float ShotCooldown => Bound?.ShotCooldown ?? 0f;
    public bool IsOutOfAmmo => Bound?.OutOfAmmo ?? false;

    /// <summary>The enemy Robot it aims at; null when nothing is in range.</summary>
    public Robot? CurrentTarget
    {
        get
        {
            if (Bound is not TurretState turret || turret.Target.IsNone)
            {
                return null;
            }

            var controller = MatchController.FindFor(this);
            return controller != null && controller.TryGetRobotByNetId(turret.Target.Value, out Robot? robot)
                && robot != null && GodotObject.IsInstanceValid(robot) && robot.IsAlive ? robot : null;
        }
    }

    public string GetStatusLabel(MatchController? match = null)
    {
        Building? owner = Building;
        if (owner == null || !owner.IsAlive)
        {
            return "Destroyed";
        }

        if (owner.IsUnderConstruction)
        {
            return "Under construction";
        }

        MatchController? controller = match ?? MatchController.FindFor(this);
        int ammo = controller != null ? controller.Goods.Available(owner.Side, GoodsContexts.At(owner)).Ammo : 0;
        if (ammo <= 0)
        {
            return "No Ammo in Stockpile";
        }

        return CurrentTarget is Robot target
            ? $"Firing at {target.DisplayName}  •  Stockpile Ammo: {ammo}"
            : $"Ready  •  Stockpile Ammo: {ammo}";
    }

    public override void _Ready()
    {
        _building ??= GetParentOrNull<Building>();
    }

    /// <summary>Runs this Turret alone in the match, <paramref name="deltaTime"/> long (tests and staging), then plays its events.</summary>
    public void TickTurret(float deltaTime, MatchController? match = null)
    {
        Building? owner = Building;
        if (owner == null || owner.IsNetworkProxy || owner.Simulation == null)
        {
            return;
        }

        MatchController? controller = match ?? MatchController.FindFor(this);
        owner.Simulation.TickTurret(owner.Id, controller != null && controller.HasMatchEnded, deltaTime);
        controller?.PlayTickEvents();
        SyncView();
    }

    /// <summary>Turns the head towards the Turret's target.</summary>
    internal void SyncView()
    {
        Building? owner = Building;
        if (owner == null || CurrentTarget is not Robot target || _turretHead == null || !GodotObject.IsInstanceValid(_turretHead))
        {
            return;
        }

        Vector3 ownerPos = owner.IsInsideTree() ? owner.GlobalPosition : owner.Position;
        Vector3 targetPos = target.IsInsideTree() ? target.GlobalPosition : target.Position;
        Vector3 dir = targetPos - ownerPos;
        dir.Y = 0f;
        if (dir.LengthSquared() >= 0.001f)
        {
            _turretHead.Rotation = new Vector3(0f, Mathf.Atan2(dir.X, dir.Z), 0f);
        }
    }
}
