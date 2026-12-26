using System.Linq;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Matches;

namespace NexusClash.Simulation.Views;

/// <summary>The ports a viewer knows.</summary>
public static partial class Observer
{
    private static ValueList<PortView> PortsFor(Match match, SideId? viewer) => match.Ports.Count == 0 ? []
        : [.. match.Ports.Where(port => viewer is not SideId side || match.Fog.HasDiscovered(side, port.Building)).Select(port => new PortView(port.Building, match.GetBuilding(port.Building).Side, port.Reach))];
}
