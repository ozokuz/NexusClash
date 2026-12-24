using System;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Goods;
using NexusClash.Systems.Goods;

namespace NexusClash.Match;

/// <summary>Value snapshot of a building's core gameplay tuning.</summary>
[Serializable]
public struct BuildingTuning
{
    public GoodAmounts Cost;
    public float ConstructionSeconds;
    public int MaxHp;
    public float SightRange;
}

/// <summary>Value snapshot of an automatic factory production recipe.</summary>
[Serializable]
public struct FactoryRecipeTuning
{
    public DefinitionId OutputGood;
    public int OutputAmount;
    public GoodAmounts InputCost;
    public float CycleSeconds;
}
