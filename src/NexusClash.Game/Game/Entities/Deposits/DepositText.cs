using System;
using System.Collections.Generic;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Matches;
using NexusClash.Simulation.Views;

namespace NexusClash.Entities.Deposits;

/// <summary>The words for how full a Deposit is and what becomes of it.</summary>
public static class DepositText
{
    /// <summary>"Wood 140/200, growing", "Ore 75/200", "Ore 2/3, 45% cleared", "Water, never runs out", "Stone, gives nothing", "Berries, emptied: grows back in time"; ends in "(last seen)" out of sight.</summary>
    /// <param name="deposit">What the viewer sees or remembers of it.</param>
    /// <param name="good">Its Good's name.</param>
    /// <param name="growth">How the match's Deposits grow; null when none do.</param>
    /// <param name="stump">What the viewer can tell of the empty place, when it is a stump of a fill.</param>
    public static string Of(DepositView deposit, string good, DepositGrowthRecord? growth, StumpOutlook? stump = null)
    {
        string text = deposit.Kind switch
        {
            _ when deposit.IsBurning => $"{good} {deposit.Yield}/{deposit.MaxYield}, burning",
            _ when deposit.StandsEmpty => $"{good}, gives nothing",
            _ when deposit.IsYoung && !deposit.IsDepleted => $"{(deposit.Youth == DepositYouth.Planted ? "Planted" : "Young")} {good.ToLowerInvariant()} {deposit.Yield}/{deposit.MaxYield}, too small to give a lee",
            DepositKind.Steady => $"{good}, never runs out",
            _ when stump is StumpOutlook outlook => $"{good}, {(outlook.WaitsForStorm ? "cleared" : deposit.Youth == DepositYouth.Shoot ? "a new shoot" : "a stump")}: {Of(outlook)}",
            DepositKind.Renewable when deposit.WillReturn => $"{good}, emptied: grows back in time",
            DepositKind.Renewable when growth != null && deposit.Yield < deposit.MaxYield * growth.HealthyShare => $"{good} {deposit.Yield}/{deposit.MaxYield}, growing slowly",
            _ when deposit.IsGrowing => $"{good} {deposit.Yield}/{deposit.MaxYield}, growing",
            DepositKind.Renewable => $"{good} {deposit.Yield}/{deposit.MaxYield}, grows back",
            _ => $"{good} {deposit.Yield}/{deposit.MaxYield}",
        };
        text = deposit.ClearedPercent > 0 ? $"{text}, {deposit.ClearedPercent}% cleared" : text;
        return deposit.IsVisible ? text : $"{text} (last seen)";
    }

    /// <summary>"back within 3:20 if nobody passes", "stays gone while a road is here": what becomes of a stump.</summary>
    private static string Of(StumpOutlook stump) => stump switch
    {
        { KeptBy: StumpKeeper.Road } => "stays gone while a road is here or planned",
        { KeptBy: StumpKeeper.Stake } => "stays gone while the ground is staked out",
        { KeptBy: StumpKeeper.Building } => "stays gone while a building is here",
        { WaitsForStorm: true } => "comes back with the next Storm if nobody passes",
        { SecondsAtMost: > 0f } when (int)Math.Ceiling(stump.SecondsAtMost) is int left => $"back within {left / 60}:{left % 60:00} if nobody passes",
        _ => "may be back by now",
    };

    /// <summary>"Without it the Storm gets to your Sawmill and 2 more": who would lose their cover with it.</summary>
    public static string Spares(IReadOnlyList<string> buildings)
    {
        ArgumentNullException.ThrowIfNull(buildings);
        return $"Without it the Storm gets to {buildings[0]}{(buildings.Count > 1 ? $" and {buildings.Count - 1} more" : string.Empty)}";
    }
}
