using NexusClash.Simulation.Goods;

namespace NexusClash.Simulation.Definitions;

/// <summary>The land rules of an economy: how many Claims a Side has, how it gets more, and how long a stake and a take-down last.</summary>
public sealed record LandRecord
{
    /// <summary>The Claims each Side starts with.</summary>
    public int OpeningClaims { get; init; }

    /// <summary>The Claims each Charter brings.</summary>
    public int ClaimsPerCharter { get; init; }

    /// <summary>What each Charter costs, in the order a Side raises them; it starts without any of these.</summary>
    public ValueList<CharterRecord> Charters { get; init; } = [];

    /// <summary>How long a stake without a building is its Side's alone, in seconds.</summary>
    public int StakeSeconds { get; init; }

    /// <summary>How long taking a finished building down takes, in seconds, before its Claim is free again.</summary>
    public int TakeDownSeconds { get; init; }
}

/// <summary>One Charter: the <paramref name="Credits"/> and <paramref name="Goods"/> it costs.</summary>
public sealed record CharterRecord(int Credits, GoodAmounts Goods);
