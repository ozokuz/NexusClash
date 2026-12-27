using NexusClash.Simulation.Goods;

namespace NexusClash.Simulation.Definitions;

/// <summary>
/// The Side may pay for an ear in a building of a rival that it sees (Match.Ears.cs): it then knows what lies there and what is made or studied, out of sight too, for as long as it pays.
/// Everybody can have one looked for in a building of their own, whether they know this or not.
/// </summary>
/// <param name="Most">How many ears it can have.</param>
/// <param name="Price">What one costs for each <paramref name="EverySeconds"/>, the first of them at once.</param>
/// <param name="SearchCost">What it costs to have one building looked through.</param>
/// <param name="MostTold">The most of one Good that an ear can be made to tell of: nobody would believe more.</param>
public sealed record BuyEars(int Most, GoodAmounts Price, int EverySeconds, GoodAmounts SearchCost, int MostTold) : CardEffect
{
    internal override bool IsOfUse(MatchFacts match) => match.Mode.Stores != null && match.Sides > 1;

    internal override void RequireSane(string owner, CardTargetKind target) =>
        Require(target == CardTargetKind.OwnSide && Most > 0 && Price.Total > 0 && EverySeconds > 0 && SearchCost.Total > 0 && MostTold > 0, owner);
}

/// <summary>
/// The Side's fighters can take a Cart of an enemy instead of robbing it (Match.Marque.cs): they hold it up, and whoever took it pulls it home with everything on it. They also carry more away from
/// the shelf of a post by the road.
/// </summary>
/// <param name="Seconds">How long they have to be at it without being hit.</param>
/// <param name="SpeedPercent">How fast a fighter pulls a Cart, in percent of what a Worker does.</param>
/// <param name="ShelfArmful">How much one of them takes from a shelf at a time.</param>
public sealed record TakeCarts(float Seconds, int SpeedPercent, int ShelfArmful) : CardEffect
{
    internal override bool IsOfUse(MatchFacts match) => match.Mode.Carts != null && !match.Mode.IsCombatOff && match.Sides > 1;

    internal override void RequireSane(string owner, CardTargetKind target) =>
        Require(target == CardTargetKind.OwnSide && Seconds > 0f && SpeedPercent is > 0 and <= 100 && ShelfArmful > 0, owner);
}

/// <summary>
/// The Side can make a Market Post of its own a port for all (Match.Ports.cs): nobody is hurt or robbed in its circle, whoever they are, and any two other Sides whose roads lead there can trade with
/// each other at it.
/// </summary>
/// <param name="Reach">The radius of the circle in metres, from the middle of the Market Post.</param>
/// <param name="KeepsPercent">What part of what others trade there stays with its owner.</param>
/// <param name="QuietSeconds">How long nobody must have hit the Market Post before it can open.</param>
public sealed record OpenPorts(float Reach, int KeepsPercent, int QuietSeconds) : CardEffect
{
    internal override bool IsOfUse(MatchFacts match) => match.Mode.Offers != null && match.Sides > 1;

    internal override void RequireSane(string owner, CardTargetKind target) =>
        Require(target == CardTargetKind.OwnSide && Reach > 0f && KeepsPercent is >= 0 and < 100 && QuietSeconds >= 0, owner);
}
