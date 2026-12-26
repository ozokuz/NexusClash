using NexusClash.Simulation.Glades;

namespace NexusClash.Simulation.Definitions;

/// <summary>
/// A Worker of the Side who listens at the edge of a closed Glade learns all that is inside, with every Choice and what it costs.
/// </summary>
public sealed record ReadClosedGlades : CardEffect
{
    internal override bool IsOfUse(MatchFacts match) => match.HasGlades;

    internal override void RequireSane(string owner, CardTargetKind target) => Require(target == CardTargetKind.OwnSide, owner);
}

/// <summary>
/// Crews of the Side have one more way to deal with a Glade, beside the plain one: for each Choice they take one or the other. Any Glade the Side opens stays asleep while it only
/// has a way that doesn't wake it.
/// </summary>
/// <param name="TimePercent">How long the work takes, in percent of the usual time.</param>
/// <param name="Choices">How many of its Choices they may take.</param>
/// <param name="RewardPercent">How much they get for each, in percent of all of it.</param>
/// <param name="IsFree">True when they pay none of the Goods a Choice asks for.</param>
/// <param name="Wakes">True when everything that lives there wakes up, and its clock goes on whatever they take; false when it stays asleep and its clock doesn't start.</param>
public sealed record AddGladeWay(int TimePercent, int Choices, int RewardPercent, bool IsFree, bool Wakes) : CardEffect
{
    /// <summary>What the creatures it wakes do from then on; null for one that wakes none.</summary>
    public CreatureTask? Woken { get; init; }

    /// <summary>The kinds of people and creatures that never talk to a Side again that did this once.</summary>
    public ValueList<DefinitionId> TurnsAway { get; init; } = [];

    internal override bool IsOfUse(MatchFacts match) => match.HasGlades;

    internal override void RequireSane(string owner, CardTargetKind target) => Require(target == CardTargetKind.OwnSide && TimePercent > 0 && Choices > 0 && RewardPercent > 0 && Woken?.IsSane != false, owner);
}

/// <summary>
/// What guards a Perilous Glade can be led home and holds one gate from then on, without Ammo, as long as it is fed; a machine takes power. Which one that is and what it eats is in
/// the Choice of its Glade (<see cref="Events.Effects.KeepGuardian"/>), which nobody else sees.
/// </summary>
/// <param name="Most">How many the Side can keep.</param>
/// <param name="HungerCycles">For how many Weather cycles on end it can go hungry before it turns on the nearest thing.</param>
public sealed record KeepGuardians(int Most, int HungerCycles) : CardEffect
{
    internal override bool IsOfUse(MatchFacts match) => match.HasGlades;

    internal override void RequireSane(string owner, CardTargetKind target) => Require(target == CardTargetKind.OwnSide && Most > 0 && HungerCycles > 0, owner);
}

/// <summary>
/// The Side can build emptied Glades up again. What that opens is an <see cref="OpenContent"/> of the same technology, and where each goes is in its record (<see cref="Glades.Ruins.Rebuilt"/>); this only
/// says that it takes Glades.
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
