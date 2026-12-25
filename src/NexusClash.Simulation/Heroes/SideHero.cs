using NexusClash.Simulation.Matches;

namespace NexusClash.Simulation.Heroes;

/// <summary>
/// A Side's one Hero: the Unit while it lives, and once it died the time until the Side gets one for
/// free. The timer is the Side's, so it runs on without a Hero building and whichever Hero comes next.
/// </summary>
public sealed class SideHero
{
    private int _unit;
    private float _respawnSeconds;

    /// <summary>The live Hero, on the ground or inside a building; none while the Side has none.</summary>
    public EntityId Unit => new(_unit);

    public bool IsAlive => _unit != 0;

    /// <summary>Seconds until a finished Hero building brings the Side's Hero; 0 when one would at once.</summary>
    public float RespawnSeconds => _respawnSeconds;

    internal void Take(EntityId unit)
    {
        _unit = unit.Value;
        _respawnSeconds = 0f;
    }

    internal void Lose(float respawnSeconds)
    {
        _unit = 0;
        _respawnSeconds = respawnSeconds;
    }

    internal void Tick(float seconds) => _respawnSeconds = SimMath.Max(0f, _respawnSeconds - seconds);

    internal void Walk(IStateWalker walker)
    {
        walker.Walk(ref _unit);
        walker.Walk(ref _respawnSeconds);
    }
}
