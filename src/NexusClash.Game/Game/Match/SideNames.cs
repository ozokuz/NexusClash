using NexusClash.Simulation;

namespace NexusClash.Match;

/// <summary>The colour names players know each Side by: Cyan, Orange, Lime and Magenta.</summary>
public static class SideNames
{
    /// <summary>The name of <paramref name="side"/>, as shown in the HUD and on the results screen.</summary>
    public static string Of(SideId side) => side.ToString();
}
