using NexusClash.Simulation.Economy;

namespace NexusClash.Simulation.Definitions;

/// <summary>
/// No work goes on at the stake or the Construction site: its Side can't build on that stake, and a site makes no progress. Nobody can pull such a stake out, and its time stands still.
/// </summary>
public sealed record HoldPlace : CardEffect
{
    internal override void RequireSane(string owner, CardTargetKind target) => Require(target == CardTargetKind.RivalPlace, owner);
}

/// <summary>
/// The card ends as soon as somebody has stood at its target for long enough: a Worker or a Hero of the Side it hit, or of any rival of the sender when it hit nobody more than others. Several are no faster than the fastest
/// of them, and it starts anew when all have left.
/// </summary>
/// <param name="WorkerSeconds">How long a Worker needs.</param>
/// <param name="HeroSeconds">How long a Hero needs.</param>
/// <param name="Within">How near they have to be, in metres.</param>
public sealed record EndWhenRead(int WorkerSeconds, int HeroSeconds, float Within) : CardEffect
{
    internal override void RequireSane(string owner, CardTargetKind target) =>
        Require(target is CardTargetKind.RivalPlace or CardTargetKind.Ground && HeroSeconds > 0 && WorkerSeconds >= HeroSeconds && Within > 0f, owner);
}

/// <summary>
/// Every load whose way passes the place pays <paramref name="ExtraPerMille"/> thousandths of its Freight on top, whoever's it is, and whoever played the card gets that. It is no obstacle: Units walk through it, and no
/// way becomes longer.
/// </summary>
/// <param name="Width">How near a way has to come to pass it, in metres. No other is put as near as twice that.</param>
public sealed record TollFreight(int ExtraPerMille, float Width) : CardEffect
{
    /// <summary>What it takes for a piece whose Freight is <paramref name="each"/>.</summary>
    public Credits TollOn(Credits each) => new(each.Hundredths * ExtraPerMille / 1000);

    internal override void RequireSane(string owner, CardTargetKind target) => Require(target == CardTargetKind.Ground && ExtraPerMille is >= 1 and <= 10_000 && Width > 0f, owner);
}

/// <summary>As it begins it takes one of the Schemes its Side holds and tells everybody which. When there is none, whoever played it pays that Side <paramref name="NoneCredits"/>.</summary>
public sealed record TakeHeldScheme(int NoneCredits) : CardEffect
{
    public override bool ShowsAt(BuildingRecord building, MatchDefinitions definitions) => building.IsHq;

    internal override void RequireSane(string owner, CardTargetKind target) => Require(target == CardTargetKind.RivalSide && NoneCredits >= 0, owner);
}

/// <summary>Nobody buys or sells Shares of the card's Side, and a Final Call on it stands still.</summary>
public sealed record CloseShareTrade : CardEffect
{
    public override bool ShowsAt(BuildingRecord building, MatchDefinitions definitions) => building.IsHq;

    internal override bool IsOfUse(MatchFacts match) => match.Mode.Economy?.Shares != null;

    internal override void RequireSane(string owner, CardTargetKind target) => Require(target is CardTargetKind.AnySide or CardTargetKind.RivalSide or CardTargetKind.OwnSide, owner);
}

/// <summary>
/// The first time a rival's card or a shock that begins after it closes a building of the Side or its Branches, the Side gets <paramref name="Credits"/> and the card ends. What its own cards close doesn't count.
/// </summary>
public sealed record InsureClosings(int Credits) : CardEffect
{
    public override bool ShowsAt(BuildingRecord building, MatchDefinitions definitions) => building.IsHq;

    internal override void RequireSane(string owner, CardTargetKind target) => Require(target == CardTargetKind.OwnSide && Credits > 0, owner);
}

/// <summary>The building, or every building of the Side and its Branches, works at this many thousandths of its speed, and so do the Workers of a Station. At 0 it is closed and keeps what it was making.</summary>
/// <param name="PerMille">While the card works.</param>
/// <param name="AfterPerMille">In its aftermath (<see cref="CardRecord.AfterSeconds"/>).</param>
public sealed record ChangeSpeed(int PerMille, int AfterPerMille = 1000) : CardEffect
{
    public override bool NeedsWork => true;

    internal override bool ShowsAfter => AfterPerMille != 1000;

    public override bool ShowsAt(BuildingRecord building, MatchDefinitions definitions) => building.StationGood != null || building.IsAutomaticFactory || building.IsProductionBuilding;

    internal override void RequireSane(string owner, CardTargetKind target) =>
        Require(target is CardTargetKind.OwnBuilding or CardTargetKind.OwnSide && PerMille is >= 1 and <= 10_000 && AfterPerMille is >= 0 and <= 10_000, owner);
}
