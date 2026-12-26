using NexusClash.Simulation.Definitions;

namespace NexusClash.Simulation.Peoples.Gifts;

/// <summary>The Side with the flag, and nobody else, knows the next <paramref name="Storms"/> Storms and which Map event comes after the one that is on or next.</summary>
public sealed record SeeAhead(int Storms) : PeopleGift
{
    internal override void RequireSane(string owner, MatchModeRecord mode, NeutralPeopleRecord people) => Require(Storms >= 1, owner);
}
