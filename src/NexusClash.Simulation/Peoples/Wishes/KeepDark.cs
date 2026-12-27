using NexusClash.Simulation.Definitions;

namespace NexusClash.Simulation.Peoples.Wishes;

/// <summary>No building that burns or shines (<see cref="BuildingRecord.IsBright"/>) stands within <paramref name="Range"/> metres of the settlement. One is an insult by whoever owns it, once a cycle ends.</summary>
public sealed record KeepDark(float Range) : PeopleWish
{
    internal override WishProgress ProgressOf(IPeopleHost host, PeopleState people, SideId side)
    {
        int lights = host.CountNear(people, side, building => building.IsBright, Range);
        return new WishProgress(lights, 0, lights == 0);
    }

    internal override WishAnswer Judge(IPeopleHost host, PeopleState people, SideId side) => ProgressOf(host, people, side).IsMet ? WishAnswer.Met : WishAnswer.Insulted;

    internal override void RequireSane(string owner, MatchModeRecord mode, NeutralPeopleRecord people) => Require(Range > 0f, owner);
}
