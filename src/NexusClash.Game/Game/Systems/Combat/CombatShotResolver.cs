using System;
using Godot;
using NexusClash.App;
using NexusClash.Entities;
using NexusClash.Match;
using NexusClash.Simulation.MapGeneration;
using NexusClash.Systems.Lan;
using NexusClash.World;

namespace NexusClash.Systems.Combat;

/// <summary>
/// Resolves ranged shots for Combat robots and Turrets: reveals High-ground shooters to the
/// target's side, applies damage or uphill miss feedback, spawns tracers, plays audio and
/// notifies LAN replication.
/// </summary>
public static class CombatShotResolver
{
    private static readonly Random _fallbackCosmeticRandom = new();

    /// <summary>
    /// True when a shot from <paramref name="shooterPos"/> to <paramref name="targetPos"/> climbs
    /// across a Cliff onto High ground. Level, downhill and straight-up-Ramp shots return false.
    /// </summary>
    public static bool IsUphillCliffShot(MapTerrain? terrain, Vector3 shooterPos, Vector3 targetPos)
    {
        return terrain != null
            && terrain.IsHighGroundOver(targetPos.ToNumerics(), shooterPos.ToNumerics())
            && terrain.CrossesCliffUpward(shooterPos.ToNumerics(), targetPos.ToNumerics());
    }

    public static void ResolveShot(
        MatchController? match,
        SideEntity shooter,
        SideEntity target,
        Vector3 muzzlePos,
        Vector3 aimTargetPos,
        int damage)
    {
        Vector3 shooterPos = GetWorldPosition(shooter);
        Vector3 targetPos = GetWorldPosition(target);
        MapTerrain? terrain = match?.Map?.Terrain;

        if (terrain != null && terrain.IsHighGroundOver(shooterPos.ToNumerics(), targetPos.ToNumerics()))
        {
            float revealSeconds = match?.Config?.HighGroundRevealSeconds ?? 0f;
            if (revealSeconds > 0f)
            {
                match?.FogOfWar?.RevealEntityToSide(target.Side, shooter, revealSeconds);
            }
        }

        float missChance = IsUphillCliffShot(terrain, shooterPos, targetPos)
            ? Mathf.Clamp(match?.Config?.UphillMissChance ?? 0f, 0f, 1f)
            : 0f;
        bool missed = missChance > 0f && (missChance >= 1f || match!.Random.NextDouble() < missChance);

        Vector3 endPos = missed ? ComputeMissEndpoint(muzzlePos, aimTargetPos, match?.CosmeticRandom ?? _fallbackCosmeticRandom) : aimTargetPos;
        if (!missed)
        {
            target.TakeDamage(damage);
        }

        CombatTracer.Spawn(muzzlePos, endPos, shooter.Side, isMiss: missed);
        if (shooter.IsVisibleToPlayer)
        {
            NexusClashAudio.PlayCue(shooter, AudioCue.Shoot);
        }

        var lan = LanSession.From(shooter);
        if (lan != null && lan.IsLanHost && match?.LanSync != null)
        {
            match.LanSync.NotifyHostCombatShot(shooter, target, muzzlePos, endPos, missed);
        }
    }

    private static Vector3 ComputeMissEndpoint(Vector3 muzzlePos, Vector3 aimTargetPos, Random cosmetic)
    {
        var flatDir = new Vector3(aimTargetPos.X - muzzlePos.X, 0f, aimTargetPos.Z - muzzlePos.Z);
        Vector3 lateral = flatDir.LengthSquared() > 1e-4f
            ? new Vector3(-flatDir.Z, 0f, flatDir.X).Normalized()
            : Vector3.Right;

        float side = cosmetic.Next(2) == 0 ? -1f : 1f;
        float lateralOffset = 1.1f + (float)cosmetic.NextDouble() * 0.5f;
        float verticalOffset = 0.2f + (float)cosmetic.NextDouble() * 0.6f;
        return aimTargetPos + lateral * (side * lateralOffset) + Vector3.Up * verticalOffset;
    }

    private static Vector3 GetWorldPosition(Node3D node)
    {
        return node.IsInsideTree() ? node.GlobalPosition : node.Position;
    }
}
