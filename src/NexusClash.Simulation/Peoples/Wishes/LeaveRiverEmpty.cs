using NexusClash.Simulation.Definitions;

namespace NexusClash.Simulation.Peoples.Wishes;

/// <summary>Nobody builds or lays a road in the dry river. It is an insult: what stands there when a cycle ends is a grudge.</summary>
public sealed record LeaveRiverEmpty : PeopleWish
{
    internal override WishProgress ProgressOf(IPeopleHost host, PeopleState people, SideId side)
    {
        int things = host.ThingsInRiverOf(people, side);
        return new WishProgress(things, 0, things == 0);
    }

    internal override WishAnswer Judge(IPeopleHost host, PeopleState people, SideId side) => ProgressOf(host, people, side).IsMet ? WishAnswer.Met : WishAnswer.Insulted;

    internal override void RequireSane(string owner, MatchModeRecord mode, NeutralPeopleRecord people) => Require(people.River != null, owner);
}
