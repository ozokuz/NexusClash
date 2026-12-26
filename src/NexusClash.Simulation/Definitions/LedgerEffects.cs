using System.Collections.Generic;
using NexusClash.Simulation.Goods;

namespace NexusClash.Simulation.Definitions;

/// <summary>
/// Passive: each hit of the Hero in a row on the same target does <paramref name="BonusPerHit"/> more damage than the one before, up to
/// <paramref name="MaxBonus"/> more than the first. <paramref name="ResetSeconds"/> without a hit, or a hit on another target, starts it anew.
/// </summary>
public sealed record GrowingHits(int BonusPerHit, int MaxBonus, float ResetSeconds) : AbilityEffect
{
    internal override void RequireSane(string owner) => Require(BonusPerHit >= 1 && ResetSeconds > 0f, owner, "never grows");
}

/// <summary>
/// Cast at an explored point: a trap that only the Hero's Team sees lies there until the first enemy Unit comes within <paramref name="Radius"/>, which takes
/// <paramref name="Damage"/> and <paramref name="Conditions"/>. A Side has at most <paramref name="MaxTraps"/>; one more takes the oldest away.
/// </summary>
/// <param name="ArmSeconds">How long after it is laid nothing sets it off.</param>
public sealed record LayTrap(float Radius, float ArmSeconds, int MaxTraps, int Damage, ValueList<UnitCondition> Conditions) : AbilityEffect
{
    internal override void RequireSane(string owner)
    {
        Require(MaxTraps >= 1, owner, "lays no trap");
        UnitCondition.RequireSane(Conditions, owner);
    }
}

/// <summary>
/// Cast with a choice, the share of every Good of its Side it spends: the Side's <paramref name="Units"/> within the radius, the Hero too when it is one of
/// them, share out <paramref name="ArmourPerHoard"/> armour for each 1 of Hoard that was, up to <paramref name="MaxArmour"/> each, for <paramref name="Seconds"/>.
/// </summary>
public sealed record SpendForArmour(float Radius, float ArmourPerHoard, int MaxArmour, float Seconds, ValueList<DefinitionId> Units) : AbilityEffect
{
    internal override void RequireSane(string owner) => Require(ArmourPerHoard > 0f && Seconds > 0f, owner, "gives no armour, or for no time");

    /// <summary>What spending <paramref name="share"/> of <paramref name="stockpile"/> takes: whole Goods of each, rounded down.</summary>
    public static GoodAmounts CostOf(GoodAmounts stockpile, float share)
    {
        List<GoodAmount> cost = [];
        foreach (GoodAmount stored in stockpile)
        {
            int amount = (int)SimMath.Floor(stored.Amount * SimMath.Clamp(share, 0f, 1f));
            if (amount > 0)
            {
                cost.Add(stored with { Amount = amount });
            }
        }

        return [.. cost];
    }

    /// <summary>The armour each of <paramref name="units"/> gets for <paramref name="hoard"/>.</summary>
    internal int ArmourEach(int hoard, int units) => units == 0 ? 0 : SimMath.Min(MaxArmour, (int)SimMath.Floor(hoard * ArmourPerHoard / units));
}

/// <summary>Passive: Retraining in the Side's own buildings within the radius costs <paramref name="Discount"/> less, a share of each Good; what is left to pay is rounded to the nearest whole number, but is never nothing.</summary>
public sealed record CheaperRetraining(float Radius, float Discount) : AbilityEffect
{
    internal override void RequireSane(string owner) => Require(Discount is > 0f and < 1f, owner, "does nothing, or gives Retraining away");

    /// <summary>What is left to pay of <paramref name="full"/> with <paramref name="discount"/> off.</summary>
    public static GoodAmounts CostOf(GoodAmounts full, float discount)
    {
        if (discount <= 0f)
        {
            return full;
        }

        List<GoodAmount> cost = [];
        foreach (GoodAmount amount in full)
        {
            int rounded = (int)SimMath.Floor((amount.Amount * (1f - discount)) + 0.5f);
            cost.Add(amount with { Amount = SimMath.Max(SimMath.Min(1, amount.Amount), rounded) });
        }

        return [.. cost];
    }
}

/// <summary>Cast: each finished building of the Side adds <paramref name="Amount"/> of whichever of <paramref name="Goods"/> it has least of then, the first of them when it has as many.</summary>
public sealed record TaxBuildings(int Amount, ValueList<DefinitionId> Goods) : AbilityEffect
{
    internal override void RequireSane(string owner) => Require(Amount >= 1 && Goods.Count > 0, owner, "collects nothing");
}
