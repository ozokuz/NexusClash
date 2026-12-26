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

/// <summary>
/// What guards a Perilous Glade can be led home and holds one gate from then on, without Ammo, as long as it is fed; on a world without life it takes power. No rule reads this before there are
/// Glades (#134), so it is of no use anywhere until then.
/// </summary>
/// <param name="Most">How many the Side can keep.</param>
/// <param name="HungerCycles">For how many Weather cycles on end it can go hungry before it turns on the nearest thing.</param>
public sealed record KeepGuardians(int Most, int HungerCycles) : CardEffect
{
    internal override bool IsOfUse(MatchFacts match) => match.HasGlades;

    internal override void RequireSane(string owner, CardTargetKind target) => Require(target == CardTargetKind.OwnSide && Most > 0 && HungerCycles > 0, owner);
}

/// <summary>
/// The Side can build an emptied Glade up again: a Quiet one as a well or a garden, a Perilous one as a small fort, a Forbidden one as a machine that makes a rare Good out of nothing. Whoever
/// takes it can use it as well. No rule reads this before there are Glades (#134), so it is of no use anywhere until then.
/// </summary>
public sealed record RebuildGlades : CardEffect
{
    internal override bool IsOfUse(MatchFacts match) => match.HasGlades;

    internal override void RequireSane(string owner, CardTargetKind target) => Require(target == CardTargetKind.OwnSide, owner);
}

/// <summary>
/// A Worker of the Side with a gift stays at a settlement and speaks for it there, until a rival brings a richer one. No rule reads this before there are settlements (#134), so it is of no use
/// anywhere until then.
/// </summary>
/// <param name="Gift">How many Goods the gift has at least.</param>
/// <param name="Favours">How many favours it can ask for: shelter in a Storm, a guide, or a gate shut to an enemy.</param>
public sealed record SendEnvoys(int Gift, int Favours) : CardEffect
{
    internal override bool IsOfUse(MatchFacts match) => match.HasSettlements;

    internal override void RequireSane(string owner, CardTargetKind target) => Require(target == CardTargetKind.OwnSide && Gift > 0 && Favours > 0, owner);
}
