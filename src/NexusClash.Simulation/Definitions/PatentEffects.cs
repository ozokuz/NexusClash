using System.Linq;
using NexusClash.Simulation.Economy;

namespace NexusClash.Simulation.Definitions;

/// <summary>Buildings of other Sides count as good neighbours for the Side's own, and their chimneys don't slow those. Its own chimneys still do.</summary>
public sealed record WelcomeRivalNeighbours : CardEffect
{
    public override bool ShowsAt(BuildingRecord building, MatchDefinitions definitions) => building?.IsAutomaticFactory == true;

    internal override bool IsOfUse(MatchFacts match) => match.Mode.Economy?.Neighbourhood != null;

    internal override void RequireSane(string owner, CardTargetKind target) => Require(target == CardTargetKind.OwnSide, owner);
}

/// <summary>Whoever takes a Share the Side holds, its own or another's, pays <paramref name="PerMille"/> thousandths of what a held one costs.</summary>
public sealed record RaiseHeldSharePrice(int PerMille) : CardEffect
{
    /// <summary>More than this, and several such cards could take the sums out of 64 bits.</summary>
    private const int Most = 10_000;

    public override bool ShowsAt(BuildingRecord building, MatchDefinitions definitions) => building?.IsHq == true;

    /// <summary>What a held Share costs with this card as well, when it costs <paramref name="perMille"/> thousandths of the usual without it.</summary>
    public int Raise(int perMille) => perMille * PerMille / 1000;

    internal override bool IsOfUse(MatchFacts match) => match.Mode.Economy?.Shares != null;

    internal override void RequireSane(string owner, CardTargetKind target) => Require(target == CardTargetKind.OwnSide && PerMille is >= 1000 and <= Most, owner);
}

/// <summary>
/// Goods the Side sells on the Market reach the Shelf <paramref name="Seconds"/> later, so that all of them bring what the first one does. Those it bought itself, or got from a partner or a loan, go at once,
/// or it could make a Good dear and sell at that price.
/// </summary>
public sealed record DelaySales(int Seconds) : CardEffect
{
    public override bool ShowsAt(BuildingRecord building, MatchDefinitions definitions) => building?.IsHq == true;

    internal override void RequireSane(string owner, CardTargetKind target) => Require(target == CardTargetKind.OwnSide && Seconds >= 1, owner);
}

/// <summary>The Side names one Good, once. Of what a rival gets for it on the Market <paramref name="PerMille"/> thousandths go to the Side.</summary>
public sealed record BrandGood(int PerMille) : CardEffect
{
    public override bool ShowsAt(BuildingRecord building, MatchDefinitions definitions) => building?.IsHq == true;

    /// <summary>What the brand gets of a sale that brings <paramref name="earned"/> and of which other brands took <paramref name="taken"/>: together never more than there is.</summary>
    public Credits PartOf(Credits earned, Credits taken) => new(SimMath.Min(earned.Hundredths - taken.Hundredths, earned.Hundredths * PerMille / 1000));

    internal override void RequireSane(string owner, CardTargetKind target) => Require(target == CardTargetKind.OwnSide && PerMille is >= 1 and <= 1000, owner);
}

/// <summary>
/// The card names a Good. For what the Side made of it and sells on the Market it gets <paramref name="PerMille"/> thousandths of the price. What it bought, or got from others, brings what it always does,
/// or buying and selling in a circle would earn. Of several such cards the best one counts.
/// </summary>
public sealed record MedalGood(int PerMille) : CardEffect
{
    public override bool ShowsAt(BuildingRecord building, MatchDefinitions definitions) => building?.IsHq == true;

    /// <summary><paramref name="made"/>, which its own Goods brought, with the medal.</summary>
    public static Credits Raise(Credits made, int perMille) => new(made.Hundredths * perMille / 1000);

    internal override void RequireSane(string owner, CardTargetKind target) => Require(target == CardTargetKind.OwnSide && PerMille is >= 1000 and <= 10_000, owner);
}

/// <summary>The Side names a Raw resource, another one every <paramref name="EverySeconds"/> at most. A batch that lacks any other Raw resource takes that one instead, piece for piece.</summary>
public sealed record ReplaceRawGoods(int EverySeconds) : CardEffect
{
    public override bool ShowsAt(BuildingRecord building, MatchDefinitions definitions) => definitions?.RecipesOf(building.Id).Any(recipe => IsOfUse(recipe, definitions)) == true;

    /// <summary>True when <paramref name="recipe"/> needs something that another Good could replace.</summary>
    public static bool IsOfUse(FactoryRecipeRecord recipe, MatchDefinitions definitions)
    {
        System.ArgumentNullException.ThrowIfNull(recipe);
        return recipe.Inputs.Any(input => IsRaw(input.Good, definitions));
    }

    /// <summary>True for a Good that comes out of the ground.</summary>
    public static bool IsRaw(DefinitionId good, MatchDefinitions definitions)
    {
        System.ArgumentNullException.ThrowIfNull(definitions);
        return definitions.GetGood(good).DepositYield > 0;
    }

    internal override bool IsOfUse(MatchFacts match) => match.Definitions.Recipes.Any(recipe => IsOfUse(recipe, match.Definitions));

    internal override void RequireSane(string owner, CardTargetKind target) => Require(target == CardTargetKind.OwnSide && EverySeconds >= 1, owner);
}

/// <summary>
/// The Side chooses up to <paramref name="Buildings"/> of its factories that run at full speed with nobody inside. What stops a building through its people (<see cref="StopWork"/>) can't be played on one, and ends
/// when it is chosen.
/// </summary>
public sealed record RunWithoutCrew(int Buildings) : CardEffect
{
    /// <summary>True for a building that somebody works in: a factory of either kind.</summary>
    public static bool MayRun(BuildingRecord building) => building != null && (building.IsAutomaticFactory || building.Produces.Count > 0);

    internal override bool IsOfUse(MatchFacts match) => match.Factions.Any(faction =>
        faction.Buildings.Any(id => match.Definitions.GetBuilding(id) is { } building && MayRun(building) && match.Definitions.CrewOf(faction, id) != null));

    internal override void RequireSane(string owner, CardTargetKind target) => Require(target == CardTargetKind.OwnSide && Buildings >= 1, owner);
}

/// <summary>The Side hears of everything that is announced to everybody <paramref name="Seconds"/> earlier: Traders, contracts and whatever else asks for a head start (Match.HeadStarts.cs).</summary>
public sealed record HearNewsEarly(int Seconds) : CardEffect
{
    public override bool ShowsAt(BuildingRecord building, MatchDefinitions definitions) => building?.IsHq == true;

    internal override bool IsOfUse(MatchFacts match) => match.HasShocks || match.Mode.Economy?.Contracts != null || (match.Mode.Economy?.Traders != null && match.HasLandings);

    internal override void RequireSane(string owner, CardTargetKind target) => Require(target == CardTargetKind.OwnSide && Seconds >= 1, owner);
}

/// <summary>The Side may fold up a building that uses a Claim and open it on another free place, for nothing. It is closed for <paramref name="Seconds"/> while it moves.</summary>
public sealed record FoldBuildings(int Seconds) : CardEffect
{
    public override bool ShowsAt(BuildingRecord building, MatchDefinitions definitions) => building?.IsHq == true;

    internal override bool IsOfUse(MatchFacts match) => match.Mode.Economy?.Land != null;

    internal override void RequireSane(string owner, CardTargetKind target) => Require(target == CardTargetKind.OwnSide && Seconds >= 1, owner);
}
