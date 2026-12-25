using NexusClash.Simulation.Definitions;

namespace NexusClash.Systems.Production;

/// <summary>The words for room under a Unit cap, which the match counts in half places.</summary>
public static class UnitPlaces
{
    /// <summary>What a tooltip adds for a Unit that takes half a place.</summary>
    public const string HalfNote = "Takes half a place of the Unit cap.";

    /// <summary>"8", "8½" or "½" for <paramref name="halfPlaces"/> half places.</summary>
    public static string Format(int halfPlaces)
    {
        int whole = halfPlaces / UnitRecord.WholePlace;
        return halfPlaces % UnitRecord.WholePlace == 0 ? $"{whole}" : whole == 0 ? "½" : $"{whole}½";
    }
}
