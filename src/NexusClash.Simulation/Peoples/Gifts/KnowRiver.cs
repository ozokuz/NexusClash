using NexusClash.Simulation.Definitions;

namespace NexusClash.Simulation.Peoples.Gifts;

/// <summary>The Side is told <paramref name="Cycles"/> Weather cycles ahead that the river comes back.</summary>
public sealed record KnowRiver(int Cycles) : PeopleGift
{
    internal override void RequireSane(string owner, MatchModeRecord mode, NeutralPeopleRecord people) => Require(Cycles >= 1 && people.River != null, owner);
}
