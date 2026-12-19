using Godot;
using NexusClash.Entities.Robots;
using NexusClash.Match;
using NexusClash.Simulation.Views;

namespace NexusClash.Entities.Buildings.Turret;

/// <summary>
/// The Turret part of a building view: it reads the Turret from the local viewer's match view
/// (<see cref="TurretView"/>), turns the Turret head towards its target and shows its status. The
/// match fires the Turret in its building's slot of the Side phase, 1 Ammo per shot from the Side's Goods.
/// </summary>
public sealed partial class TurretBehavior : Node
{
    [Export] private Node3D? _turretHead;
    [Export] private Building? _building;

    public Building? Building => _building ??= GetParentOrNull<Building>();

    /// <summary>The Turret as the match view shows it; null outside a match or to another Team.</summary>
    private TurretView? Shown => Building?.ShownDetail?.Turret;

    public bool IsOutOfAmmo => Shown?.OutOfAmmo ?? false;

    /// <summary>The enemy Robot it aims at; null when nothing is in range.</summary>
    public Robot? CurrentTarget
    {
        get
        {
            if (Shown is not TurretView turret || turret.TargetId.IsNone)
            {
                return null;
            }

            var controller = MatchController.FindFor(this);
            return controller != null && controller.TryGetRobot(turret.TargetId, out Robot? robot)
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

        int ammo = Shown?.StockpileAmmo ?? 0;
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
