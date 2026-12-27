using NexusClash.Simulation.Definitions;

namespace NexusClash.Simulation.Peoples.Wishes;

/// <summary>No two Sides fight within <paramref name="Range"/> metres of the settlement for a whole cycle. A fight there spoils it for everybody, and is an insult by whoever attacked first.</summary>
public sealed record KeepQuiet(float Range) : PeopleWish
{
    internal override WishProgress ProgressOf(IPeopleHost host, PeopleState people, SideId side)
    {
        bool isQuiet = people.Valley!.StruckFirst == null;
        return new WishProgress(isQuiet ? 0 : 1, 0, isQuiet);
    }

    internal override WishAnswer Judge(IPeopleHost host, PeopleState people, SideId side) =>
        people.Valley!.StruckFirst is not SideId first ? WishAnswer.Met : first == side ? WishAnswer.Insulted : WishAnswer.Unmet;

    internal override void RequireSane(string owner, MatchModeRecord mode, NeutralPeopleRecord people) => Require(Range > 0f, owner);
}
