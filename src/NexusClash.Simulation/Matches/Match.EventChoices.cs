using NexusClash.Simulation.Events;
using NexusClash.Simulation.Orders;
using NexusClash.Simulation.Peoples;

namespace NexusClash.Simulation.Matches;

/// <summary>What Sides say at an open Map event, or at one that went on after its Close (<see cref="ITakesChoices"/>).</summary>
public sealed partial class Match
{
    private OrderRejection ChooseAtEvent(SideId side, MatchOrder order)
    {
        MapEventRun? run = _event is { Contest: ITakesChoices } open && open.Id == order.Target ? open : _leftOpen is { Contest: ITakesChoices } left && left.Id == order.Target ? left : null;
        if (PeopleOf(order.Target) is PeopleState people)
        {
            return ChooseAtPeople(people, side, order.Value, order.Point);
        }

        if (run?.Contest is not ITakesChoices contest)
        {
            return OrderRejection.EventNotOpen;
        }

        return Hosted(run, () =>
        {
            OrderRejection rejection = contest.MayChoose(this, side, order.Value, order.Point);
            if (rejection == OrderRejection.None)
            {
                contest.Choose(this, side, order.Value, order.Point);
            }

            return rejection;
        });
    }
}
