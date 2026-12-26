using NexusClash.Simulation;

namespace NexusClash.Match;

/// <summary>The colour names players know each Side by: Cyan, Orange, Lime and Magenta.</summary>
public static class SideNames
{
    /// <summary>The name of <paramref name="side"/>, as shown in the HUD and on the results screen.</summary>
    public static string Of(SideId side) => side.ToString();

    /// <summary>Who holds a Share: a Side, or for <see cref="SideId.Neutral"/> a gentleman who does it for somebody.</summary>
    public static string OfHolder(SideId holder) => holder == SideId.Neutral ? "a gentleman" : Of(holder);
}
