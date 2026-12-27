using NexusClash.Simulation.Definitions;

namespace NexusClash.Simulation.Peoples.Wishes;

/// <summary>
/// They move into the town that invites them, onto free ground within <paramref name="TownRange"/> metres of one of its buildings. There <paramref name="PerMille"/> thousandths of its Workers have to stand within
/// <paramref name="Range"/> metres of the stage for <paramref name="Seconds"/> seconds of each cycle. Too small a crowd is an insult, but not in the cycle in which they moved in: they leave, and a Cart with them.
/// </summary>
/// <param name="StaysCycles">After how many cycles in one town they leave as friends, so that another can invite them. Whoever had them has to wait for a cycle.</param>
public sealed record FillHouse(int PerMille, int Seconds, float Range, float TownRange, int StaysCycles) : PeopleWish
{
    internal override WishProgress ProgressOf(IPeopleHost host, PeopleState people, SideId side)
    {
        int watched = people.Stage!.Host == side ? people.Stage.Watched : 0;
        return new WishProgress(watched, Seconds, watched >= Seconds);
    }

    // A cycle is judged when the next one has begun.
    internal override WishAnswer Judge(IPeopleHost host, PeopleState people, SideId side) =>
        ProgressOf(host, people, side).IsMet ? WishAnswer.Met
        : people.Stage!.Host == side && people.Stage.Since < host.Cycle - 1 ? WishAnswer.Insulted
        : WishAnswer.Unmet;

    internal override void RequireSane(string owner, MatchModeRecord mode, NeutralPeopleRecord people) =>
        Require(PerMille is > 0 and <= 1000 && Seconds >= 1 && Range > 0f && TownRange > 0f && StaysCycles >= 1 && people.River == null, owner);
}
