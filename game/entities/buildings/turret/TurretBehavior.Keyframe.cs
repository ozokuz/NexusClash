using NexusClash.Entities.Robots;
using NexusClash.Match;

namespace NexusClash.Entities.Buildings.Turret;

public sealed partial class TurretBehavior
{
    /// <summary>A Turret's cooldown, target and Ammo in a keyframe (ADR 0009).</summary>
    internal sealed record Keyframe(float ShotCooldown, KeyframeRef CurrentTarget, bool OutOfAmmo);

    internal Keyframe CaptureKeyframe(MatchController match) =>
        new(shotCooldown, match.RefOf(currentTarget), outOfAmmo);

    internal void RestoreKeyframe(Keyframe keyframe, MatchController match)
    {
        shotCooldown = keyframe.ShotCooldown;
        currentTarget = match.Resolve<Robot>(keyframe.CurrentTarget);
        outOfAmmo = keyframe.OutOfAmmo;
    }
}
