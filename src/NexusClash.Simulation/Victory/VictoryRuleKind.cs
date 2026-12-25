using System;

namespace NexusClash.Simulation.Victory;

/// <summary>The victory rules a Match mode can name. Zero is none of them, so that a mode without one is refused.</summary>
public enum VictoryRuleKind
{
    /// <summary>The last Team with an HQ wins (<see cref="HqDestructionVictory"/>).</summary>
    HqDestruction = 1,

    /// <summary>The last Team not bought out wins, or the one worth the most at the Closing Bell (<see cref="BuyoutVictory"/>).</summary>
    Buyout = 2,
}

/// <summary>Makes the rule each <see cref="VictoryRuleKind"/> stands for.</summary>
public static class VictoryRules
{
    public static IVictoryRule Create(VictoryRuleKind kind) => kind switch
    {
        VictoryRuleKind.HqDestruction => new HqDestructionVictory(),
        VictoryRuleKind.Buyout => new BuyoutVictory(),
        _ => throw new ArgumentOutOfRangeException(nameof(kind), kind, "Unknown victory rule."),
    };
}
