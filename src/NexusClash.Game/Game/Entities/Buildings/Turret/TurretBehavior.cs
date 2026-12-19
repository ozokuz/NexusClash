using System.Collections.Generic;
using Godot;
using NexusClash.App;
using NexusClash.Entities.Robots;
using NexusClash.Match;
using NexusClash.Simulation;
using NexusClash.Systems.Combat;
using NexusClash.Simulation.Goods;
using NexusClash.Systems.Goods;

namespace NexusClash.Entities.Buildings.Turret;

/// <summary>
/// Stationary defense behavior for the Turret building.
/// Automatically targets the nearest alive enemy Robot within range (measured from the target's edge),
/// spends 1 Ammo per shot from the owning side's Stockpile, and stops firing when Ammo runs out.
/// Ported 1:1 from Unity's TurretBehavior.
/// </summary>
public sealed partial class TurretBehavior : Node
{
    [Export] private Node3D? _turretHead;
    [Export] private Building? _building;
    private float _shotCooldown;
    private Robot? _currentTarget;
    private bool _outOfAmmo;

    /// <summary>Adds this Turret's cooldown, target and ammo to the state hash.</summary>
    public void AppendStateHash(StateHasher hasher)
    {
        hasher.Add(_shotCooldown);
        hasher.Add(_currentTarget);
        hasher.Add(_outOfAmmo);
    }

    public Building? Building => _building ??= GetParentOrNull<Building>();
    public float ShotCooldown => _shotCooldown;
    public Robot? CurrentTarget => _currentTarget;
    public bool IsOutOfAmmo => _outOfAmmo;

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

        if (_currentTarget != null && GodotObject.IsInstanceValid(_currentTarget) && _currentTarget.IsAlive)
        {
            return $"Firing at {_currentTarget.DisplayName}  •  Stockpile Ammo: {ammo}";
        }

        return $"Ready  •  Stockpile Ammo: {ammo}";
    }

    public override void _Ready()
    {
        _building ??= GetParentOrNull<Building>();
    }

    public void TickTurret(float deltaTime, MatchController? match = null)
    {
        Building? owner = Building;
        if (owner == null || !owner.IsOperational || owner.IsNetworkProxy)
        {
            _currentTarget = null;
            return;
        }

        MatchController? controller = match ?? MatchController.FindFor(this);
        if (controller == null || controller.Config == null || controller.HasMatchEnded)
        {
            _currentTarget = null;
            return;
        }

        if (deltaTime > 0f && _shotCooldown > 0f)
        {
            _shotCooldown = Mathf.Max(0f, _shotCooldown - deltaTime);
        }

        MatchConfig config = controller.Config;
        float range = Mathf.Max(0.5f, config.TurretRange);
        int damage = Mathf.Max(1, config.TurretDamage);
        float interval = Mathf.Max(0.05f, config.TurretShotInterval);

        Robot? target = FindNearestEnemyRobotInRange(owner, controller, owner.Side, range);
        _currentTarget = target;

        GoodsContext at = GoodsContexts.At(owner);
        _outOfAmmo = controller.Goods.Available(owner.Side, at).Ammo <= 0;

        if (target == null)
        {
            return;
        }

        Vector3 targetPos = target.IsInsideTree() ? target.GlobalPosition : target.Position;
        AimVisualsAt(owner, targetPos);

        if (_outOfAmmo || _shotCooldown > 0f)
        {
            return;
        }

        if (!controller.Goods.TryCharge(owner.Side, at, new GoodAmounts(0, 0, 0, 0, 1)))
        {
            _outOfAmmo = true;
            return;
        }

        _shotCooldown = interval;
        _outOfAmmo = controller.Goods.Available(owner.Side, at).Ammo <= 0;

        Vector3 ownerPos = owner.IsInsideTree() ? owner.GlobalPosition : owner.Position;
        Vector3 muzzlePos = ownerPos + Vector3.Up * 1.6f;
        Vector3 aimTargetPos = targetPos + Vector3.Up * 0.85f;
        CombatShotResolver.ResolveShot(controller, owner, target, muzzlePos, aimTargetPos, damage);
    }

    private static Robot? FindNearestEnemyRobotInRange(Building owner, MatchController controller, SideId mySide, float range)
    {
        Robot? nearest = null;
        float bestDist = float.MaxValue;
        Vector3 myPos = owner.IsInsideTree() ? owner.GlobalPosition : owner.Position;

        foreach (SideId enemySide in controller.EnemiesOf(mySide))
        {
            IReadOnlyList<Robot> enemyRobots = controller.GetRobots(enemySide);
            for (int i = 0; i < enemyRobots.Count; i++)
            {
                Robot candidate = enemyRobots[i];
                if (candidate == null || !GodotObject.IsInstanceValid(candidate) || !candidate.IsAlive || !candidate.IsInsideTree())
                {
                    continue;
                }

                float dist = candidate.GetHorizontalDistanceToEdge(myPos);
                if (dist > range + 0.05f || dist >= bestDist)
                {
                    continue;
                }

                if (controller.FogOfWar != null && controller.FogOfWar.IsInitialized
                    && !controller.FogOfWar.IsEntityVisibleTo(mySide, candidate))
                {
                    continue;
                }

                bestDist = dist;
                nearest = candidate;
            }
        }

        return nearest;
    }

    private void AimVisualsAt(Building owner, Vector3 targetWorldPos)
    {
        Vector3 ownerPos = owner.IsInsideTree() ? owner.GlobalPosition : owner.Position;
        Vector3 dir = targetWorldPos - ownerPos;
        dir.Y = 0f;
        if (dir.LengthSquared() < 0.001f)
        {
            return;
        }

        if (_turretHead != null && GodotObject.IsInstanceValid(_turretHead))
        {
            float yaw = Mathf.Atan2(dir.X, dir.Z);
            _turretHead.Rotation = new Vector3(0f, yaw, 0f);
        }
    }
}
