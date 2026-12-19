using System;
using Godot;
using NexusClash.App;
using NexusClash.Entities;
using NexusClash.Match;
using NexusClash.Simulation.Matches;
using NexusClash.Systems.Lan;
using NexusClash.World;

namespace NexusClash.Systems.Combat;

/// <summary>
/// Plays a <see cref="ShotFired"/> event the local viewer saw: the tracer (a miss lands off to one
/// side, picked by this view's own random numbers, never the match's) and the Shoot cue when the
/// shooter is visible to the player. A shot from a hidden shooter (no <see cref="ShotFired.Shooter"/>)
/// draws no tracer. <see cref="SendToLan"/> sends the LAN Host's shot packet for every shot.
/// </summary>
public static class CombatEffects
{
    private static readonly Random _cosmetic = new();

    public static void Play(MatchController match, ShotFired shot)
    {
        ArgumentNullException.ThrowIfNull(match);
        ArgumentNullException.ThrowIfNull(shot);
        if (shot.Shooter.IsNone)
        {
            return;
        }

        Vector3 muzzle = shot.Position.ToGodot();
        Vector3 aim = shot.TargetPoint.ToGodot();
        Vector3 end = shot.Hit ? aim : MissEndpoint(muzzle, aim, _cosmetic);
        CombatTracer.Spawn(muzzle, end, shot.Side, isMiss: !shot.Hit);

        match.TryGetEntityByNetId(shot.Shooter.Value, out SideEntity? shooter);
        if (shooter != null && GodotObject.IsInstanceValid(shooter) && shooter.IsVisibleToPlayer)
        {
            NexusClashAudio.PlayCue(shooter, AudioCue.Shoot);
        }
    }

    /// <summary>On the LAN Host: sends <paramref name="shot"/> (unfiltered: each Guest judges it by its own sight) to the Guests.</summary>
    public static void SendToLan(MatchController match, ShotFired shot)
    {
        ArgumentNullException.ThrowIfNull(match);
        ArgumentNullException.ThrowIfNull(shot);
        match.TryGetEntityByNetId(shot.Shooter.Value, out SideEntity? shooter);
        match.TryGetEntityByNetId(shot.Target.Value, out SideEntity? target);
        if (shooter == null || !GodotObject.IsInstanceValid(shooter))
        {
            return;
        }

        Vector3 muzzle = shot.Position.ToGodot();
        Vector3 aim = shot.TargetPoint.ToGodot();
        Vector3 end = shot.Hit ? aim : MissEndpoint(muzzle, aim, _cosmetic);
        var lan = LanSession.From(shooter);
        if (lan != null && lan.IsLanHost && match.LanSync != null)
        {
            match.LanSync.NotifyHostCombatShot(shooter, target, muzzle, end, !shot.Hit);
        }
    }

    /// <summary>Where a missed shot from <paramref name="muzzle"/> at <paramref name="aim"/> is drawn: beside and above the target.</summary>
    public static Vector3 MissEndpoint(Vector3 muzzle, Vector3 aim, Random cosmetic)
    {
        ArgumentNullException.ThrowIfNull(cosmetic);
        var flatDir = new Vector3(aim.X - muzzle.X, 0f, aim.Z - muzzle.Z);
        Vector3 lateral = flatDir.LengthSquared() > 1e-4f ? new Vector3(-flatDir.Z, 0f, flatDir.X).Normalized() : Vector3.Right;
        float side = cosmetic.Next(2) == 0 ? -1f : 1f;
        float lateralOffset = 1.1f + (float)cosmetic.NextDouble() * 0.5f;
        float verticalOffset = 0.2f + (float)cosmetic.NextDouble() * 0.6f;
        return aim + lateral * (side * lateralOffset) + Vector3.Up * verticalOffset;
    }
}
