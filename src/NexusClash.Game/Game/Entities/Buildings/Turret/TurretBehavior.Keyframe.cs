using NexusClash.Entities.Robots;
using NexusClash.Match;

namespace NexusClash.Entities.Buildings.Turret;

public sealed partial class TurretBehavior
{
    /// <summary>A Turret's cooldown, target and Ammo in a keyframe (ADR 0009).</summary>
    internal sealed record Keyframe(float ShotCooldown, KeyframeRef CurrentTarget, bool OutOfAmmo);

    internal Keyframe CaptureKeyframe(MatchController match) =>
        new(_shotCooldown, match.RefOf(_currentTarget), _outOfAmmo);

    internal void RestoreKeyframe(Keyframe keyframe, MatchController match)
    {
        _shotCooldown = keyframe.ShotCooldown;
        _currentTarget = match.Resolve<Robot>(keyframe.CurrentTarget);
        _outOfAmmo = keyframe.OutOfAmmo;
    }
}
