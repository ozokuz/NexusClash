namespace NexusClash.Simulation.Definitions;

/// <summary>
/// A Worker of the Side who listens at the edge of a closed Glade learns all that is inside, with every Choice and what it costs. No rule reads this before there are Glades (#134), so it is of no
/// use anywhere until then.
/// </summary>
public sealed record ReadClosedGlades : CardEffect
{
    internal override bool IsOfUse(MatchFacts match) => match.HasGlades;

    internal override void RequireSane(string owner, CardTargetKind target) => Require(target == CardTargetKind.OwnSide, owner);
}

/// <summary>Crews of the Side have one more way to deal with a Glade. No rule reads this before there are Glades (#134), so it is of no use anywhere until then.</summary>
/// <param name="TimePercent">How long the work takes, in percent of the usual time.</param>
/// <param name="Choices">How many of its Choices they may take.</param>
/// <param name="RewardPercent">How much they get for each, in percent of all of it.</param>
/// <param name="IsFree">True when they pay none of the Goods a Choice asks for.</param>
/// <param name="Wakes">True when everything that lives there wakes up; false when it stays asleep and its clock doesn't start.</param>
public sealed record AddGladeWay(int TimePercent, int Choices, int RewardPercent, bool IsFree, bool Wakes) : CardEffect
{
    internal override bool IsOfUse(MatchFacts match) => match.HasGlades;

    internal override void RequireSane(string owner, CardTargetKind target) => Require(target == CardTargetKind.OwnSide && TimePercent > 0 && Choices > 0 && RewardPercent > 0, owner);
}
