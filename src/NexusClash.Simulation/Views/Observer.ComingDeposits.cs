using System.Collections.Generic;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Matches;

namespace NexusClash.Simulation.Views;

/// <summary>What is about to come down, as a viewer knows it.</summary>
public static partial class Observer
{
    private static ValueList<ComingDepositView> ComingFor(Match match, SideId? side)
    {
        if (match.ComingDeposits.Count == 0)
        {
            return [];
        }

        List<ComingDepositView> known = [];
        foreach (ComingDeposit coming in match.ComingDeposits)
        {
            if (side is not SideId viewer || match.KnowsComing(viewer, coming))
            {
                FillRecord fill = match.FillOf(coming.Kind);
                known.Add(new ComingDepositView(coming.Id, fill.Id, coming.Place, fill.Footprint, match.SecondsToComing(coming), coming.IsOwned ? coming.For : null, match.ComingForSale?.Id == coming.Id));
            }
        }

        return [.. known];
    }
}
