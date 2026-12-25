using NexusClash.Simulation.Matches;

namespace NexusClash.Simulation.Combat;

/// <summary>
/// A Turret's weapon in a <see cref="Match"/>: its cooldown, the enemy Unit it aims at and whether
/// its Side's Stockpile ran out of Ammo. Damage, interval and range come from its building record.
/// </summary>
public sealed class TurretState
{
    private float _shotCooldown;
    private EntityId _target;
    private bool _outOfAmmo;
    private int _shotsLeft;

    internal TurretState()
    {
    }

    internal TurretState(int magazine)
    {
        _shotsLeft = magazine;
    }

    public float ShotCooldown { get => _shotCooldown; internal set => _shotCooldown = value; }

    /// <summary>The enemy Unit it aims at this tick; none when nothing is in range.</summary>
    public EntityId Target { get => _target; internal set => _target = value; }

    /// <summary>True when its Side has no Ammo to fire.</summary>
    public bool OutOfAmmo { get => _outOfAmmo; internal set => _outOfAmmo = value; }

    /// <summary>The shots left in its own Magazine; 0 for one that fires its Side's Goods.</summary>
    public int ShotsLeft { get => _shotsLeft; internal set => _shotsLeft = value; }

    internal void Walk(IStateWalker walker)
    {
        walker.Walk(ref _shotCooldown);
        int target = _target.Value;
        walker.Walk(ref target);
        _target = new EntityId(target);
        walker.Walk(ref _outOfAmmo);
        walker.Walk(ref _shotsLeft);
    }
}
