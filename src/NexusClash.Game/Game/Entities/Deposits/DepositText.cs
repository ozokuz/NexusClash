using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Views;

namespace NexusClash.Entities.Deposits;

/// <summary>The words for how full a Deposit is and what becomes of it.</summary>
public static class DepositText
{
    /// <summary>"Wood 140/200, growing", "Ore 75/200", "Water, never runs out", "Berries, emptied: grows back in time"; ends in "(last seen)" out of sight.</summary>
    /// <param name="deposit">What the viewer sees or remembers of it.</param>
    /// <param name="good">Its Good's name.</param>
    /// <param name="growth">How the match's Deposits grow; null when none do.</param>
    public static string Of(DepositView deposit, string good, DepositGrowthRecord? growth)
    {
        string text = deposit.Kind switch
        {
            DepositKind.Steady => $"{good}, never runs out",
            DepositKind.Renewable when deposit.WillReturn => $"{good}, emptied: grows back in time",
            DepositKind.Renewable when growth != null && deposit.Yield < deposit.MaxYield * growth.HealthyShare => $"{good} {deposit.Yield}/{deposit.MaxYield}, growing slowly",
            _ when deposit.IsGrowing => $"{good} {deposit.Yield}/{deposit.MaxYield}, growing",
            DepositKind.Renewable => $"{good} {deposit.Yield}/{deposit.MaxYield}, grows back",
            _ => $"{good} {deposit.Yield}/{deposit.MaxYield}",
        };
        return deposit.IsVisible ? text : $"{text} (last seen)";
    }
}
