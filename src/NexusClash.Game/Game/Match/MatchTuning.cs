using System;
using NexusClash.Simulation;
using NexusClash.Simulation.Goods;
using NexusClash.Systems.Goods;

namespace NexusClash.Match;

/// <summary>Value snapshot of a building's core gameplay tuning.</summary>
[Serializable]
public struct BuildingTuning
{
    public int WoodCost;
    public int OreCost;
    public float ConstructionSeconds;
    public int MaxHp;
    public float SightRange;
}

/// <summary>Value snapshot of an automatic factory production recipe.</summary>
[Serializable]
public struct FactoryRecipeTuning
{
    public GoodType OutputGood;
    public int OutputAmount;
    public GoodAmounts InputCost;
    public float CycleSeconds;
}
