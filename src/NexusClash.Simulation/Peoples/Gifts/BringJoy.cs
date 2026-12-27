using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Peoples.Wishes;

namespace NexusClash.Simulation.Peoples.Gifts;

/// <summary>
/// In the cycle after a full house (<see cref="FillHouse"/>) the people of the town where they are have one comfort more without any Goods. The Units of a Faction that knows no comforts work and walk
/// <paramref name="WorkSpeed"/> times as fast in place of that. It belongs to whoever has them in town, not to the flag: a town full of strangers doesn't laugh for somebody else.
/// </summary>
/// <param name="GuestLiking">From which liking on another Side sees the whole town while they play.</param>
public sealed record BringJoy(float WorkSpeed, int GuestLiking) : PeopleGift
{
    internal override void RequireSane(string owner, MatchModeRecord mode, NeutralPeopleRecord people) => Require(WorkSpeed >= 1f && GuestLiking >= 1 && people.WishOf<FillHouse>() != null, owner);
}
