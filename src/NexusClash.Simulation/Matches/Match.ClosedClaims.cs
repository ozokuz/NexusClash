using System.Collections.Generic;
using System.Linq;
using NexusClash.Simulation.Buildings;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Economy;

namespace NexusClash.Simulation.Matches;

/// <summary>A shock that closes a Claim of every owner for a while and puts others up for auction (<see cref="CloseClaims"/>).</summary>
public sealed partial class Match
{
    private void CloseOneOfEach(CloseClaims effect)
    {
        SideId[] owners = [.. _sides.Where(side => !IsBranch(side) && !IsOutOfPlay(side))];
        List<List<BuildingState>> offered = [.. owners.Select(ClosableOf)];
        foreach (BuildingState building in EvenLoss.OneEach(offered, WorthOf, (_, _) => true, EventRandom) ?? [])
        {
            CloseFor(building, works => works.Close((int)TicksOf(effect.Seconds)));
        }

        if (_auctionHouse is AuctionHouse house && LandRules != null)
        {
            for (int i = 0; i < effect.Claims; i++)
            {
                house.MutableUpcoming.Insert(0, new UpcomingLot(LotKind.Claim, null, _tick));
            }
        }
    }

    private List<BuildingState> ClosableOf(SideId owner) =>
        _buildings.FindAll(building => building.Side != SideId.Neutral && OwnerOf(building.Side) == owner && building.IsOperational && !building.Works.IsClosed && SourceOf(building) != null);
}
