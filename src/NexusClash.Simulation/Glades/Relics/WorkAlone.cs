using NexusClash.Simulation.Definitions;

namespace NexusClash.Simulation.Glades.Relics;

/// <summary>It works in the building it is in, as if every place of its crew were taken, day and night and in every Storm. After each Storm it goes to the building on the Map with most empty places, and works for whoever owns that.</summary>
public sealed record WorkAlone : RelicPower
{
    internal override void RequireSane(string owner, MatchModeRecord mode) => Require(mode.Weather != null, owner);
}
