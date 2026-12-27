namespace NexusClash.Simulation.Definitions;

/// <summary>Something a Side pays in Credits, in time or in speed, which a Hero or a card can lower. Resources hold the numbers: append only.</summary>
public enum LoweredCost
{
    /// <summary>The interest on its Debt.</summary>
    Interest = 0,

    /// <summary>The Freight of what comes in at a building.</summary>
    Freight = 1,

    /// <summary>What it pays for a contract it didn't keep.</summary>
    ContractPenalty = 2,

    /// <summary>The time a factory needs to change to another recipe.</summary>
    RecipeSwitch = 3,

    /// <summary>What a chimney takes off the speed of a building beside it.</summary>
    Smoke = 4,

    /// <summary>What its Debt takes off its Worth, which is never less than the Debt itself.</summary>
    DebtInWorth = 5,

    /// <summary>What it buys on the Market. A card may also raise this one.</summary>
    Purchases = 6,

    /// <summary>What its next Charter costs, in Credits and Goods. A card may also raise this one.</summary>
    Charters = 7,
}

/// <summary>Passive: the Hero's own Side pays <paramref name="PerMille"/> thousandths of <paramref name="Cost"/>; at a building only within <paramref name="Radius"/> of the Hero, unless that is 0.</summary>
public sealed record LowerCost(LoweredCost Cost, int PerMille, float Radius) : AbilityEffect
{
    internal override void RequireSane(string owner) => Require(PerMille is >= 0 and < 1000 && Radius >= 0f && Cost is not (LoweredCost.Purchases or LoweredCost.Charters), owner, "lowers nothing, or what no Hero can");
}

/// <summary>Cast on a building that is closed to be made Bigger, or that changes to another recipe: it is ready <paramref name="Seconds"/> sooner.</summary>
public sealed record OpenSooner(float Seconds) : AbilityEffect
{
    internal override void RequireSane(string owner) => Require(Seconds > 0f, owner, "opens nothing sooner");
}

/// <summary>Cast on a finished building of the Hero's own Side: it is gone at once, and all of what it cost comes back.</summary>
public sealed record TakeApart : AbilityEffect;

/// <summary>Cast: the contract the Hero's Side has signed is due <paramref name="Seconds"/> later.</summary>
public sealed record PostponeContract(float Seconds) : AbilityEffect
{
    internal override void RequireSane(string owner) => Require(Seconds > 0f, owner, "puts nothing off");
}

/// <summary>Cast: every rival pays the Hero's Side <paramref name="PerMille"/> thousandths of what it got for Goods since the last settlement.</summary>
public sealed record TaxSales(int PerMille) : AbilityEffect
{
    internal override void RequireSane(string owner) => Require(PerMille is > 0 and <= 1000, owner, "collects nothing, or more than was sold");
}

/// <summary>Nothing: what is left of an ability in a Match mode that leaves it out.</summary>
public sealed record SwitchedOff : AbilityEffect;
