using System;
using System.Linq;
using NexusClash.Simulation.Goods;

namespace NexusClash.Simulation.Definitions;

/// <summary>
/// One thing a card does while it works, with its numbers. The match asks for the effects on a building where a rule needs them (<see cref="Matches.Match"/>, Match.Cards.cs)
/// and picks the behaviour by the record's type, so what played the card makes no difference.
/// </summary>
public abstract record CardEffect
{
    /// <summary>Whether a card with this effect that is on a whole Side shows at <paramref name="building"/>, so that whoever looks at a rival's base learns of it. Nowhere unless the effect says so, as some Schemes work in secret.</summary>
    public virtual bool ShowsAt(BuildingRecord building, MatchDefinitions definitions) => false;

    /// <summary>Whether it does nothing at a building that makes and gathers nothing, so that no card with it can be put there.</summary>
    public virtual bool NeedsWork => false;

    /// <summary>Whether it works in a mode without an economy too.</summary>
    internal virtual bool WorksWithoutEconomy => false;

    /// <summary>What it has buildings make that they wouldn't without it, so that the match knows those Goods.</summary>
    internal virtual GoodAmount? Makes => null;

    /// <summary>Whether its aftermath (<see cref="CardRecord.AfterSeconds"/>) does something to the building or Side that whoever sees the card has to know of. That of a moved price is only a price.</summary>
    internal virtual bool ShowsAfter => false;

    /// <summary>Whether it could ever do anything for a Side of <paramref name="match"/>. A Patent of which no effect could is never sold. An effect that needs a rule, a Good or a building which a match may lack says so here.</summary>
    internal virtual bool IsOfUse(MatchFacts match) => true;

    /// <summary>Refuses a <paramref name="target"/> it can't work on and numbers with which it would do nothing or make no sense, in the name of its card, the <paramref name="owner"/>. An effect checks its own here.</summary>
    internal virtual void RequireSane(string owner, CardTargetKind target)
    {
    }

    protected void Require(bool isSane, string owner)
    {
        if (!isSane)
        {
            throw new ArgumentException($"{owner} can't do this to its target: {this}.");
        }
    }
}

/// <summary>The people of the building do no work and can't leave it. What it was making keeps its progress. A building that runs without people (<see cref="RunWithoutCrew"/>) is safe from it; a card that closes a building in another way needs an effect of its own.</summary>
public sealed record StopWork : CardEffect
{
    public override bool NeedsWork => true;

    internal override void RequireSane(string owner, CardTargetKind target) => Require(target is CardTargetKind.RivalBuilding or CardTargetKind.OwnBuilding, owner);
}

/// <summary>
/// The next Scheme of a rival on the building, or on one of its Team that touches it, fails and its sender is exposed. That ends the card.
/// </summary>
/// <param name="SeenWithin">How near a rival needs a Unit or a building to see it, in metres.</param>
public sealed record GuardBuilding(float SeenWithin) : CardEffect
{
    internal override void RequireSane(string owner, CardTargetKind target) => Require(target is CardTargetKind.RivalBuilding or CardTargetKind.OwnBuilding, owner);
}

/// <summary>
/// The price of the card's Good goes by another Shelf than the one that is there. One that makes it dearer keeps pieces from sale, and one that makes it cheaper counts pieces that nobody can buy, so that
/// every trade meanwhile is priced and moves the price as always, for everybody and for automatic lines. How many pieces that is follows from the Shelf as it begins and stays so.
/// </summary>
/// <param name="PerMille">What it costs as it begins, in thousandths of what it did.</param>
/// <param name="AfterPerMille">The same for the aftermath (<see cref="CardRecord.AfterSeconds"/>).</param>
public sealed record MovePrice(int PerMille, int AfterPerMille = 1000) : CardEffect
{
    internal override void RequireSane(string owner, CardTargetKind target) => Require(target == CardTargetKind.Good && PerMille is >= 100 and <= 10_000 && AfterPerMille is >= 100 and <= 10_000, owner);
}

/// <summary>The price of the card's Good goes by the Shelf as it was when the card began, whatever is bought and sold meanwhile. Then it goes by what is there.</summary>
public sealed record FreezePrice : CardEffect
{
    internal override void RequireSane(string owner, CardTargetKind target) => Require(target == CardTargetKind.Good, owner);
}

/// <summary>Shares of the card's Side cost and bring this many thousandths of what they would, for everybody. Its Worth stays, and so does what a buyout pays for them.</summary>
public sealed record MoveSharePrice(int PerMille) : CardEffect
{
    internal override bool IsOfUse(MatchFacts match) => match.Mode.Economy?.Shares != null;

    internal override void RequireSane(string owner, CardTargetKind target) => Require(target is CardTargetKind.RivalSide or CardTargetKind.OwnSide && PerMille is >= 1 and <= 10_000, owner);
}

/// <summary>The ticker writes something that isn't true about what the card is on. Only Spectators are told so.</summary>
public sealed record SpreadFalseNews(FalseNewsKind Kind) : CardEffect
{
    internal override void RequireSane(string owner, CardTargetKind target) => Require(target == (Kind == FalseNewsKind.ShipComing ? CardTargetKind.Good : CardTargetKind.RivalSide), owner);
}

/// <summary>Whoever played it reads everything the card's Side and its Branches have written down: Credits, Stockpiles, automatic lines and the Schemes it holds.</summary>
public sealed record ReadBooks : CardEffect
{
    internal override void RequireSane(string owner, CardTargetKind target) => Require(target == CardTargetKind.RivalSide, owner);
}

/// <summary>
/// The next trades by hand of the card's Side that everybody hears of are done by a gentleman nobody knows: Shares, and Goods in lots the ticker writes about. Not even a Broker's Office reads the
/// name, and nobody sees whose the Shares are that he bought, until the last of them ends the card.
/// </summary>
/// <param name="Trades">How many.</param>
/// <param name="TellSeconds">How long after each of them the Tell is there.</param>
public sealed record HideTrades(int Trades, int TellSeconds) : CardEffect
{
    internal override void RequireSane(string owner, CardTargetKind target) => Require(target == CardTargetKind.OwnSide && Trades > 0 && TellSeconds >= 0, owner);
}

/// <summary>What <see cref="SpreadFalseNews"/> says. Resources hold the numbers: append only.</summary>
public enum FalseNewsKind
{
    /// <summary>A Trader brings the card's Good. It reads just as a true one does.</summary>
    ShipComing = 0,

    /// <summary>The card's Side is in trouble.</summary>
    SideInTrouble = 1,
}

/// <summary>The Side pays <paramref name="PerMille"/> thousandths of <paramref name="Cost"/>, at every building of its own: less than all, or for its <see cref="LoweredCost.Purchases"/> and <see cref="LoweredCost.Charters"/> perhaps more.</summary>
public sealed record LowerSideCost(LoweredCost Cost, int PerMille) : CardEffect
{
    /// <summary>What a Side pays of <paramref name="cost"/> with this card as well, when it pays <paramref name="perMille"/> thousandths without it.</summary>
    public int Lower(LoweredCost cost, int perMille) => cost == Cost ? perMille * PerMille / 1000 : perMille;

    public override bool ShowsAt(BuildingRecord building, MatchDefinitions definitions) => building?.IsHq == true;

    internal override bool IsOfUse(MatchFacts match) => Cost switch
    {
        LoweredCost.Interest => match.Mode.Economy?.Debt != null,
        LoweredCost.DebtInWorth => match.Mode.Economy is { Debt: not null, Worth: not null },
        LoweredCost.Freight => match.Mode is { Logistics: LogisticsKind.FreightedStockpile, Economy.Freight: not null },
        LoweredCost.ContractPenalty => match.Mode.Economy?.Contracts != null,
        LoweredCost.Smoke => match.Mode.Economy?.Neighbourhood != null,
        LoweredCost.Charters => match.Mode.Economy?.Land?.Charters.Count > 0,
        _ => true,
    };

    internal override void RequireSane(string owner, CardTargetKind target) => Require(PerMille >= 0 && PerMille <= (Cost is LoweredCost.Purchases or LoweredCost.Charters ? 2000 : 1000), owner);
}

/// <summary>Whenever a building of the Side makes <paramref name="Making"/>, it needs none of <paramref name="Goods"/> for it.</summary>
public sealed record WaiveInputs(DefinitionId Making, ValueList<DefinitionId> Goods) : CardEffect
{
    public override bool ShowsAt(BuildingRecord building, MatchDefinitions definitions) => definitions?.RecipesOf(building.Id).Any(Changes) == true;

    internal override bool IsOfUse(MatchFacts match) => match.Definitions.Recipes.Any(Changes);

    /// <summary>True when <paramref name="recipe"/> needs less for it.</summary>
    public bool Changes(FactoryRecipeRecord recipe)
    {
        ArgumentNullException.ThrowIfNull(recipe);
        return LeftOf(recipe, recipe.Inputs) != recipe.Inputs;
    }

    /// <summary>What <paramref name="recipe"/> still needs of <paramref name="inputs"/>.</summary>
    public GoodAmounts LeftOf(FactoryRecipeRecord recipe, GoodAmounts inputs)
    {
        ArgumentNullException.ThrowIfNull(recipe);
        if (recipe.Outputs[Making] <= 0)
        {
            return inputs;
        }

        foreach (DefinitionId good in Goods)
        {
            inputs = inputs[good] > 0 ? inputs.Less(good, inputs[good]) : inputs;
        }

        return inputs;
    }
}

/// <summary>Workers of the Side go on at a Deposit that is empty, at <paramref name="SpeedPerMille"/> thousandths of their speed.</summary>
public sealed record DigEmptyDeposits(int SpeedPerMille) : CardEffect
{
    public override bool ShowsAt(BuildingRecord building, MatchDefinitions definitions) => building?.StationGood != null;

    internal override bool IsOfUse(MatchFacts match) => match.HasDepositsThatRunOut;

    internal override void RequireSane(string owner, CardTargetKind target) => Require(SpeedPerMille is >= 1 and <= 1000, owner);
}

/// <summary>Every <paramref name="Building"/> of the Side makes <paramref name="Amount"/> of <paramref name="Good"/> beside whatever else it makes in a batch, however big it is. Several such cards add up.</summary>
public sealed record AddByProduct(DefinitionId Building, DefinitionId Good, int Amount) : CardEffect
{
    public override bool ShowsAt(BuildingRecord building, MatchDefinitions definitions) => building?.Id == Building;

    internal override bool WorksWithoutEconomy => true;

    internal override GoodAmount? Makes => new(Good, Amount);

    /// <summary>What a batch of <paramref name="outputs"/> in <paramref name="building"/> is with it.</summary>
    public GoodAmounts AddTo(DefinitionId building, GoodAmounts outputs) => building == Building && !outputs.IsEmpty ? [.. outputs, new GoodAmount(Good, Amount)] : outputs;

    internal override bool IsOfUse(MatchFacts match) => match.Factions.Any(faction => faction.Buildings.Contains(Building));

    internal override void RequireSane(string owner, CardTargetKind target) => Require(target == CardTargetKind.OwnSide && Amount >= 1, owner);
}
