using System.Collections.Generic;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Matches;
using NexusClash.Simulation.Orders;
using NexusClash.Simulation.Units;

namespace NexusClash.Simulation.Views;

/// <summary>What a viewer knows of Piles and of the Workers that carry them off.</summary>
public static partial class Observer
{
    /// <summary>Every Pile for a spectator; for a Side those its Team sees the ground of now, whoever's wreck left them.</summary>
    private static ValueList<GroundPileView> PilesFor(Match match, SideId? side)
    {
        List<GroundPileView> piles = [];
        foreach (GroundPile pile in match.Piles)
        {
            if (side is not SideId viewer || match.Fog.IsVisible(viewer, pile.Position))
            {
                piles.Add(new GroundPileView(pile.Id, pile.Good, pile.Position, pile.Amount, pile.SecondsLeft));
            }
        }

        return [.. piles];
    }

    /// <summary>The Pile <paramref name="gathering"/> is at or on its way to; null when it works a Deposit or carries cargo home.</summary>
    private static RoutePoint? PilePointOf(GatheringState gathering) =>
        !gathering.Pile.IsNone && gathering.Phase is (GatheringPhase.MovingToDeposit or GatheringPhase.Gathering)
            ? new RoutePoint(MatchOrderKind.GatherPile, gathering.PileGround)
            : null;
}
