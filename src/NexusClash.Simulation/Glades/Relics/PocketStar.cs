using NexusClash.Simulation.Definitions;

namespace NexusClash.Simulation.Glades.Relics;

/// <summary>It makes <paramref name="Power"/> power and burns nothing. The building it is in feeds what stands within <paramref name="Reach"/> cells, and carries power to Pylons as far off, as a Pylon does.</summary>
public sealed record GivePower(int Power, int Reach) : RelicPower
{
    internal override void RequireSane(string owner, MatchModeRecord mode) => Require(mode.Power != null && Power >= 1 && Reach >= 1, owner);
}

/// <summary>No Storm harms or stops anybody within <paramref name="Cells"/> cells of it, wherever it is and whoever they are.</summary>
public sealed record WarmThoseNear(int Cells) : RelicPower
{
    internal override void RequireSane(string owner, MatchModeRecord mode) => Require(mode.Weather != null && Cells >= 1, owner);
}

/// <summary>Everybody sees where it is, always, through every Fog.</summary>
public sealed record ShineForAll : RelicPower
{
    internal override void RequireSane(string owner, MatchModeRecord mode) => Require(mode.Glades != null, owner);
}

/// <summary>When whoever carries it dies, it burns for <paramref name="Seconds"/> seconds where it falls: <paramref name="Damage"/> damage each second to everything within <paramref name="Cells"/> cells.</summary>
public sealed record BurnWhenDropped(int Cells, int Damage, int Seconds) : RelicPower
{
    internal override void RequireSane(string owner, MatchModeRecord mode) => Require(!mode.IsCombatOff && Cells >= 1 && Damage >= 1 && Seconds >= 1, owner);
}
