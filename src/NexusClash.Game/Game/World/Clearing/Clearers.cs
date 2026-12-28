using NexusClash.Match;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Views;

namespace NexusClash.World.Clearing;

/// <summary>Who can clear ground, and whether there is anything to clear in a match.</summary>
public static class Clearers
{
    /// <summary>True for a Unit that can take a Clear Order in <paramref name="match"/>; never where no fill covers the Map.</summary>
    public static bool Has(MatchController? match, UnitView unit) =>
        match?.Definitions is MatchDefinitions definitions && definitions.WorldOf(match.StartSettings()).Fills.Count > 0
        && definitions.GetUnit(unit.Definition) is var record && (record.CanBuild || record.Gathering != null);
}
