using System;
using Godot;
using NexusClash.App;
using NexusClash.Entities;
using NexusClash.Match;
using NexusClash.Simulation.Combat;
using NexusClash.Simulation.Matches;
using NexusClash.World;

namespace NexusClash.Systems.Combat;

/// <summary>
/// Plays a <see cref="ShotFired"/> event the local viewer saw: the tracer (a miss lands off to one
/// side, picked by this view's own random numbers, never the match's; a blocked shot stops at a flash
/// of the target's shield) and the Shoot cue when the
/// shooter is visible to the player. A shot from a hidden shooter reaches the views as an
/// <see cref="UnseenShot"/>: a miss streaks past its target, a block flashes the shield, a hit shows only as the hit.
/// </summary>
public static class CombatEffects
{
    private static readonly Random _cosmetic = new();

    /// <summary>How long the streak of an unseen miss is, ending beside its target.</summary>
    private const float UnseenStreakLength = 1.2f;

    /// <summary>How far in front of its target a blocked shot stops, in metres.</summary>
    private const float ShieldDistance = 0.45f;

    public static void Play(MatchController match, ShotFired shot)
    {
        ArgumentNullException.ThrowIfNull(match);
        ArgumentNullException.ThrowIfNull(shot);
        Vector3 muzzle = shot.Position.ToGodot();
        Vector3 aim = shot.TargetPoint.ToGodot();
        Vector3 end = shot.Result switch
        {
            ShotResult.Missed => MissEndpoint(muzzle, aim, _cosmetic),
            ShotResult.Blocked => aim + ((muzzle - aim).Normalized() * ShieldDistance),
            _ => aim,
        };
        CombatTracer.Spawn(muzzle, end, shot.Side, result: shot.Result);

        match.TryGetEntity(shot.Shooter, out SideEntity? shooter);
        if (shooter != null && GodotObject.IsInstanceValid(shooter) && shooter.IsVisibleToPlayer)
        {
            NexusClashAudio.PlayCue(shooter, AudioCue.Shoot);
        }
    }

    /// <summary>
    /// Plays a shot from a shooter the local viewer didn't see: a miss streaks past the target from
    /// no particular way, one that scattered shows as its burst alone, a blocked shot drops onto the shield from above, and a hit shows on its target through its damage event alone.
    /// </summary>
    public static void Play(UnseenShot shot)
    {
        ArgumentNullException.ThrowIfNull(shot);
        if (shot.Hit || shot.Result == ShotResult.Scattered)
        {
            return;
        }

        Vector3 aim = shot.Position.ToGodot();
        if (shot.Result == ShotResult.Blocked)
        {
            Vector3 shield = aim + (Vector3.Up * ShieldDistance);
            CombatTracer.Spawn(shield + (Vector3.Up * UnseenStreakLength), shield, shot.Side, result: ShotResult.Blocked);
            return;
        }

        Vector3 end = MissEndpoint(aim + Vector3.Up, aim, _cosmetic);
        CombatTracer.Spawn(end + ((end - aim).Normalized() * -UnseenStreakLength), end, shot.Side, result: ShotResult.Missed);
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
