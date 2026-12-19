using System;
using System.Collections.Generic;
using System.Numerics;
using NexusClash.Simulation.Buildings;
using NexusClash.Simulation.Combat;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Goods;
using NexusClash.Simulation.MapGeneration;
using NexusClash.Simulation.Robots;

namespace NexusClash.Simulation.Matches;

/// <summary>
/// Shots, damage and the tick events views play. A shot is resolved at once: one roll on the match
/// RNG for an uphill shot across a Cliff, damage applied straight away, and a <see cref="ShotFired"/>
/// event. Where a missed shot lands and the tracer it draws are the views' business.
/// </summary>
public sealed partial class Match
{
    private static readonly Vector3 _robotMuzzle = new(0f, 1.24f, 0f);
    private static readonly Vector3 _robotAim = new(0f, 0.9f, 0f);
    private static readonly Vector3 _turretMuzzle = new(0f, 1.6f, 0f);
    private static readonly Vector3 _turretAim = new(0f, 0.85f, 0f);

    private readonly List<TickEvent> _tickEvents = new();

    /// <summary>This tick's events the game already took, kept for the <see cref="TickResult"/>.</summary>
    private readonly List<TickEvent> _eventsTaken = new();

    /// <summary>How many of <see cref="_tickEvents"/> the last <see cref="AdvanceTick"/> already reported.</summary>
    private int _tickEventsReported;

    /// <summary>The events of this tick so far (and of calls made outside a tick since); cleared when the next Side phase starts.</summary>
    public IReadOnlyList<TickEvent> TickEvents => _tickEvents;

    /// <summary>Hands over the events gathered so far and forgets them: the game plays them once.</summary>
    public List<TickEvent> TakeTickEvents()
    {
        List<TickEvent> taken = new(_tickEvents);
        KeepUnreportedEvents();
        return taken;
    }

    /// <summary>
    /// Adds every event since the last <see cref="AdvanceTick"/> to <paramref name="into"/>, those the
    /// game took included: what an order source sees of the tick it runs in.
    /// </summary>
    public void CollectEventsSinceLastTick(List<TickEvent> into)
    {
        ArgumentNullException.ThrowIfNull(into);
        into.AddRange(_eventsTaken);
        for (int i = _tickEventsReported; i < _tickEvents.Count; i++)
        {
            into.Add(_tickEvents[i]);
        }
    }

    /// <summary>Moves the gathered events not yet in a <see cref="TickResult"/> to the taken ones and clears the gathered ones.</summary>
    private void KeepUnreportedEvents()
    {
        for (int i = _tickEventsReported; i < _tickEvents.Count; i++)
        {
            _eventsTaken.Add(_tickEvents[i]);
        }

        _tickEvents.Clear();
        _tickEventsReported = 0;
    }

    /// <summary>
    /// True when a shot from <paramref name="shooter"/> at <paramref name="target"/> climbs across a
    /// Cliff onto High ground. Level, downhill and straight-up-Ramp shots are not.
    /// </summary>
    public static bool IsUphillCliffShot(MapTerrain? terrain, Vector3 shooter, Vector3 target)
    {
        return terrain != null && terrain.IsHighGroundOver(target, shooter) && terrain.CrossesCliffUpward(shooter, target);
    }

    /// <summary>Runs one tick of Turret <paramref name="id"/>'s weapon, <paramref name="seconds"/> long.</summary>
    public void TickTurret(EntityId id, bool matchEnded, float seconds = TickRate.TickSeconds)
    {
        if (_buildingsById.TryGetValue(id, out BuildingState? building) && building.Turret != null)
        {
            TickTurret(building, building.Turret, matchEnded, seconds);
        }
    }

    private void TickTurret(BuildingState turret, TurretState weapon, bool matchEnded, float seconds)
    {
        if (!turret.IsOperational || matchEnded)
        {
            weapon.Target = EntityId.None;
            return;
        }

        if (seconds > 0f && weapon.ShotCooldown > 0f)
        {
            weapon.ShotCooldown = SimMath.Max(0f, weapon.ShotCooldown - seconds);
        }

        BuildingRecord record = Definitions.GetBuilding(turret.Definition);
        float range = SimMath.Max(0.5f, record.WeaponRange);
        int damage = SimMath.Max(1, record.WeaponDamage);
        float interval = SimMath.Max(0.05f, record.ShotInterval);

        RobotState? target = NearestVisibleEnemyRobot(turret.Side, turret.Position, range, combatOnly: false);
        weapon.Target = target?.Id ?? EntityId.None;
        var at = GoodsContext.At(turret.Position);
        weapon.OutOfAmmo = Goods.Available(turret.Side, at).Ammo <= 0;
        if (target == null || weapon.OutOfAmmo || weapon.ShotCooldown > 0f)
        {
            return;
        }

        if (!Goods.TryCharge(turret.Side, at, new GoodAmounts(0, 0, 0, 0, 1)))
        {
            weapon.OutOfAmmo = true;
            return;
        }

        weapon.ShotCooldown = interval;
        weapon.OutOfAmmo = Goods.Available(turret.Side, at).Ammo <= 0;
        ResolveShot(turret.Id, turret.Side, turret.Position, turret.Position + _turretMuzzle, target.Id, target.Position + _turretAim, damage);
    }

    /// <summary>The nearest live, visible enemy Robot (only Combat robots with <paramref name="combatOnly"/>) whose edge is within <paramref name="range"/>.</summary>
    private RobotState? NearestVisibleEnemyRobot(SideId side, Vector3 from, float range, bool combatOnly)
    {
        RobotState? nearest = null;
        float best = float.MaxValue;
        foreach (RobotState candidate in _robots)
        {
            if (!candidate.IsAlive || (combatOnly && candidate.IsWorker) || MatchFormats.AreAllies(Settings.Format, candidate.Side, side))
            {
                continue;
            }

            float distance = RobotEdgeDistance(candidate, from);
            if (distance > range + 0.05f || distance >= best || !IsVisibleTo(side, candidate.Id))
            {
                continue;
            }

            best = distance;
            nearest = candidate;
        }

        return nearest;
    }

    private bool IsVisibleTo(SideId side, EntityId id) => Fog.IsVisibleTo(side, id);

    private static float RobotEdgeDistance(RobotState robot, Vector3 from)
    {
        Vector3 edge = robot.ClosestEdgePoint(from);
        float dx = from.X - edge.X;
        float dz = from.Z - edge.Z;
        return SimMath.Sqrt(dx * dx + dz * dz);
    }

    /// <summary>
    /// Fires one shot from <paramref name="shooter"/> standing at <paramref name="shooterPosition"/>:
    /// reveals a High-ground shooter to the target's Side, rolls an uphill miss, deals the damage on a
    /// hit and records a <see cref="ShotFired"/> event.
    /// </summary>
    private void ResolveShot(
        EntityId shooter, SideId side, Vector3 shooterPosition, Vector3 muzzle, EntityId target, Vector3 aim, int damage)
    {
        if (!TryGetTarget(target, out TargetShape shape))
        {
            return;
        }

        MapTerrain? terrain = Map?.Terrain;
        MatchRulesRecord rules = Definitions.Rules;
        if (terrain != null && terrain.IsHighGroundOver(shooterPosition, shape.Center) && rules.HighGroundRevealSeconds > 0f)
        {
            Fog.Reveal(shape.Side, shooter, rules.HighGroundRevealSeconds);
        }

        float missChance = IsUphillCliffShot(terrain, shooterPosition, shape.Center) ? SimMath.Clamp(rules.UphillMissChance, 0f, 1f) : 0f;
        bool missed = missChance > 0f && (missChance >= 1f || Random.NextDouble() < missChance);
        _tickEvents.Add(new ShotFired(_tick, side, muzzle, shooter, target, aim, !missed));
        if (!missed)
        {
            DealDamage(target, damage, shooter);
        }
    }

    /// <summary>Deals <paramref name="amount"/> damage from <paramref name="source"/> to a Robot or building and records it.</summary>
    private void DealDamage(EntityId target, int amount, EntityId source)
    {
        if (_robotsById.TryGetValue(target, out RobotState? robot) && robot.IsAlive)
        {
            DamageRobot(target, amount);
            _tickEvents.Add(new EntityDamaged(_tick, robot.Side, robot.Position, target, source, amount, robot.Hp));
        }
        else if (_buildingsById.TryGetValue(target, out BuildingState? building) && building.IsAlive)
        {
            DamageBuilding(target, amount);
            _tickEvents.Add(new EntityDamaged(_tick, building.Side, building.Position, target, source, amount, building.Hp));
        }
    }
}
