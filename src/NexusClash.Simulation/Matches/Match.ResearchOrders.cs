using NexusClash.Simulation.Buildings;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Orders;
using NexusClash.Simulation.Research;

namespace NexusClash.Simulation.Matches;

/// <summary>The Orders of a Match mode with research: what a building studies now, and what comes next.</summary>
public sealed partial class Match
{
    private OrderRejection SubmitResearchOrder(SideId issuer, MatchOrder order)
    {
        if (ResearchOf(issuer) is not SideResearch research)
        {
            return OrderRejection.InvalidOrder;
        }

        OrderRejection rejection = order.Kind switch
        {
            MatchOrderKind.Study => StudyNow(issuer, research, order),
            MatchOrderKind.StopStudy => StopStudy(issuer, research, order),
            _ => ChangeQueue(issuer, research, order),
        };
        if (rejection == OrderRejection.None)
        {
            DropWhatIsOutOfReach(issuer, research);
            foreach (BuildingState building in _buildings)
            {
                // Nobody waits a second for what the queue has now.
                if (building.Side == issuer && building.IsStanding && IsStudyBuilding(building) && research.OpenAt(building.Id) == null)
                {
                    OpenNext(research, building);
                }
            }
        }

        return rejection;
    }

    private OrderRejection StudyNow(SideId issuer, SideResearch research, MatchOrder order)
    {
        OrderRejection rejection = CheckStudyBuilding(issuer, order, out BuildingState? building);
        if (rejection != OrderRejection.None)
        {
            return rejection;
        }

        if (NumberIn(research, issuer, order) is not int technology)
        {
            return OrderRejection.UnknownTechnology;
        }

        rejection = CheckStudy(issuer, research, technology);
        if (rejection == OrderRejection.None && research.OpenAt(building!.Id)?.Technology == technology)
        {
            rejection = OrderRejection.AlreadySet;
        }

        if (rejection == OrderRejection.None)
        {
            CloseStudy(research, building!, queued: true);
            Open(research, building!, technology);
        }

        return rejection;
    }

    private OrderRejection StopStudy(SideId issuer, SideResearch research, MatchOrder order)
    {
        OrderRejection rejection = CheckStudyBuilding(issuer, order, out BuildingState? building);
        if (rejection == OrderRejection.None && research.OpenAt(building!.Id) == null)
        {
            rejection = OrderRejection.AlreadySet;
        }

        if (rejection == OrderRejection.None)
        {
            CloseStudy(research, building!, queued: false);
        }

        return rejection;
    }

    private OrderRejection ChangeQueue(SideId issuer, SideResearch research, MatchOrder order)
    {
        if (NumberIn(research, issuer, order) is not int technology)
        {
            return OrderRejection.UnknownTechnology;
        }

        if (order.Kind == MatchOrderKind.QueueStudy)
        {
            OrderRejection rejection = CheckReach(issuer, research, technology, research.Expected);
            if (rejection != OrderRejection.None)
            {
                return rejection;
            }

            if (research.Expected.Contains(technology))
            {
                return OrderRejection.QueueUnchanged;
            }

            if (research.Tree.OtherWayOf(technology) is int other && research.Expected.Contains(other))
            {
                return OrderRejection.OtherWayQueued;
            }

            research.Queue.Add(technology);
            return OrderRejection.None;
        }

        int at = research.Queue.IndexOf(technology);
        int to = SimMath.Clamp(order.Value, 0, SimMath.Max(0, research.Queue.Count - 1));
        if (at < 0 || (order.Kind == MatchOrderKind.MoveStudy && at == to))
        {
            return OrderRejection.QueueUnchanged;
        }

        research.Queue.RemoveAt(at);
        if (order.Kind == MatchOrderKind.MoveStudy)
        {
            research.Queue.Insert(to, technology);
        }

        return OrderRejection.None;
    }

    private OrderRejection CheckStudyBuilding(SideId issuer, MatchOrder order, out BuildingState? building)
    {
        OrderRejection rejection = ValidateOwnBuilding(issuer, order.Target, out building);
        return rejection != OrderRejection.None ? rejection
            : !IsStudyBuilding(building!) ? OrderRejection.NotAStudyBuilding
            : !building!.IsStanding ? OrderRejection.NotOperational
            : OrderRejection.None;
    }

    /// <summary>The number of the technology <paramref name="order"/> names; null when its Side has none such in this match.</summary>
    private int? NumberIn(SideResearch research, SideId side, MatchOrder order) =>
        order.Definition is DefinitionId id && research.Tree.NumberOf(id) is int number && ShownTo(side).Contains(number) ? number : null;

    /// <summary>Whether <paramref name="side"/> may begin with <paramref name="technology"/>, or go on with it, now.</summary>
    private OrderRejection CheckStudy(SideId side, SideResearch research, int technology) => CheckReach(side, research, technology, research.Known);

    /// <summary>The same once it knows all of <paramref name="known"/>.</summary>
    private OrderRejection CheckReach(SideId side, SideResearch research, int technology, TechnologySet known) =>
        research.Known.Contains(technology) ? OrderRejection.TechnologyKnown
        : OutOfReachOf(side).Contains(technology) ? OrderRejection.OtherWayTaken
        : !research.Tree.NeedsOf(technology, ShownTo(side)).Except(known).IsEmpty ? OrderRejection.NeedsOtherTechnology
        : research.Tree[technology].Tier > ProgressOf(side).Tier ? OrderRejection.NeedsTier
        : OrderRejection.None;

    /// <summary>Takes out of the queue what a fork has closed, and what needs something that is no longer to be learned before it.</summary>
    private void DropWhatIsOutOfReach(SideId side, SideResearch research)
    {
        TechnologySet shown = ShownTo(side);
        TechnologySet never = OutOfReachOf(side);
        research.Queue.RemoveAll(never.Contains);
        while (research.Queue.FindIndex(technology => !research.Tree.NeedsOf(technology, shown).Except(research.Expected).IsEmpty) is >= 0 and int at)
        {
            research.Queue.RemoveAt(at);
        }
    }
}
