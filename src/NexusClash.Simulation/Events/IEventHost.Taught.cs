using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Events.Effects;
using NexusClash.Simulation.Orders;

namespace NexusClash.Simulation.Events;

/// <summary>What only Sides can do in a Glade that have learned how (Match.Guardians.cs).</summary>
internal partial interface IEventHost
{
    /// <summary>Why <paramref name="side"/> can't take one more guardian home; none when it can.</summary>
    OrderRejection CheckKeeping(SideId side);

    void KeepGuardian(ContestResult result, KeepGuardian kept);
}
