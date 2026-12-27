using NexusClash.Simulation.Definitions;

namespace NexusClash.Simulation.Peoples.Gifts;

/// <summary>
/// Once for each flag they go where the Side points: <paramref name="DelaySeconds"/> later they sit there, and for <paramref name="StaySeconds"/> nobody fights within <paramref name="Radius"/> metres of them, as within
/// the white stones of a Map event.
/// </summary>
public sealed record StandBetween(int DelaySeconds, int StaySeconds, float Radius) : PeopleGift
{
    internal override void RequireSane(string owner, MatchModeRecord mode, NeutralPeopleRecord people) => Require(DelaySeconds >= 1 && StaySeconds >= 1 && Radius > 0f, owner);
}
