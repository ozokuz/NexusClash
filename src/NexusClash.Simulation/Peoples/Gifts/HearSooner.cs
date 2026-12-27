using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Peoples.Wishes;

namespace NexusClash.Simulation.Peoples.Gifts;

/// <summary>The Side waits for only <paramref name="Cycles"/> Weather cycles for a verdict (<see cref="BringCase"/>).</summary>
public sealed record HearSooner(int Cycles) : PeopleGift
{
    internal override void RequireSane(string owner, MatchModeRecord mode, NeutralPeopleRecord people) => Require(people.WishOf<BringCase>() is BringCase hears && Cycles >= 1 && Cycles < hears.Cycles, owner);
}
