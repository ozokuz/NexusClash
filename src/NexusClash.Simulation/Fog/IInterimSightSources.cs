using System.Collections.Generic;

namespace NexusClash.Simulation.Fog;

/// <summary>
/// Sight the match does not hold yet: a LAN Guest's Robots and buildings are the Host's proxies, so
/// the game lists where they see from. Goes away when the Guest runs the simulation itself (#24).
/// </summary>
public interface IInterimSightSources
{
    /// <summary>Adds the sight of <paramref name="side"/>'s entities the match does not hold to <paramref name="sources"/>.</summary>
    void AddSightSources(SideId side, List<SightSource> sources);
}
