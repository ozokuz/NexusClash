namespace NexusClash.Simulation.Definitions;

/// <summary>A Worker of the Side with a gift stays at a settlement and speaks for it there, until a rival brings a richer one (Match.Envoys.cs). It is of no use where no neutral people lives.</summary>
/// <param name="Gift">How many Goods the gift has at least.</param>
/// <param name="Goods">What can be given.</param>
/// <param name="Favours">How many favours each envoy can ask for: shelter in a Storm, a guide, or a gate shut to a rival.</param>
/// <param name="Voice">By how much more the people seem to like the Side when they decide on their flag.</param>
/// <param name="ShelterRange">How far from the wall of the settlement it is dry in the Storm, in metres.</param>
/// <param name="GuideRange">How far a guide shows the Side who comes and goes at each settlement, in metres.</param>
/// <param name="GuideCycles">For how many Weather cycles, the one that is on counted.</param>
/// <param name="GateCycles">For how many Weather cycles a gate is shut, the one that is on counted.</param>
public sealed record SendEnvoys(int Gift, ValueList<DefinitionId> Goods, int Favours, int Voice, float ShelterRange, float GuideRange, int GuideCycles, int GateCycles) : CardEffect
{
    internal override bool IsOfUse(MatchFacts match) => match.HasSettlements;

    internal override void RequireSane(string owner, CardTargetKind target) => Require(
        target == CardTargetKind.OwnSide && Gift > 0 && Goods.Count > 0 && Favours > 0 && Voice >= 0 && ShelterRange > 0f && GuideRange > 0f && GuideCycles > 0 && GateCycles > 0, owner);
}

/// <summary>The Side has no envoys: whoever stays at a settlement goes home, and nobody is sent. A law lays it on all.</summary>
public sealed record KeepEnvoysHome : CardEffect
{
    internal override bool IsOfUse(MatchFacts match) => match.HasSettlements;

    internal override void RequireSane(string owner, CardTargetKind target) => Require(target == CardTargetKind.OwnSide, owner);
}
