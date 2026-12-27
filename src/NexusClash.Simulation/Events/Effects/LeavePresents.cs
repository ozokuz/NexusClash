using System.Collections.Generic;
using System.Numerics;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Goods;
using NexusClash.Simulation.Matches;

namespace NexusClash.Simulation.Events.Effects;

/// <summary>Lays <paramref name="Presents"/> on the ground before the HQ of every Side that still plays.</summary>
public sealed record LeavePresents(GoodAmounts Presents) : EventEffect
{
    /// <summary>How far before the HQ they lie, in metres.</summary>
    private const float BeforeHq = 5f;

    internal override IEnumerable<GoodAmount> Goods => Presents;

    internal override void Apply(IEventHost host, ContestResult result)
    {
        foreach (SideId side in host.Sides)
        {
            if (!host.IsOut(side) && host.HomeOf(side) is Vector3 home)
            {
                host.Lay(Presents, host.OpenPlaceNear(home + new Vector3(0f, 0f, BeforeHq)));
            }
        }
    }

    internal override EventEffect WithPrize(int perMille) => new LeavePresents(Prize.Of(Presents, perMille));

    internal override void RequireSane(string owner, MatchModeRecord mode) => Require(mode.Events?.Open != null && Presents.Count > 0, owner);
}
