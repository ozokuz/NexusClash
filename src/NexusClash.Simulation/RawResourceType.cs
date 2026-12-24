using System;
using NexusClash.Simulation.Definitions;

namespace NexusClash.Simulation;

/// <summary>Raw resources gathered from Deposits in the arena.</summary>
public enum RawResourceType
{
    Wood = 0,
    Ore = 1,
    Crystal = 2
}

/// <summary>The Good each <see cref="RawResourceType"/> is, until Deposits and cargo name Goods themselves (#66).</summary>
public static class RawResourceTypeExtensions
{
    private static readonly DefinitionId _wood = new("wood");
    private static readonly DefinitionId _ore = new("ore");
    private static readonly DefinitionId _crystal = new("crystal");

    /// <summary>The definition id of the Good <paramref name="rawResource"/> is.</summary>
    public static DefinitionId ToGoodId(this RawResourceType rawResource) => rawResource switch
    {
        RawResourceType.Wood => _wood,
        RawResourceType.Ore => _ore,
        RawResourceType.Crystal => _crystal,
        _ => throw new ArgumentOutOfRangeException(nameof(rawResource), rawResource, null),
    };
}
