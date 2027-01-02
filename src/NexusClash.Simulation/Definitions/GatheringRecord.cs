namespace NexusClash.Simulation.Definitions;

/// <summary>A Unit's gathering ability: the Raw resources it gathers, how much it carries, and how long filling and unloading take.</summary>
public sealed record GatheringRecord
{
    /// <summary>The Raw resources it can gather, by Good id.</summary>
    public required ValueList<DefinitionId> Goods { get; init; }
    /// <summary>Made Goods it gathers as well where Deposits of the world hold them, such as Metal in a wreck.</summary>
    public ValueList<DefinitionId> Salvages { get; init; } = [];
    public int CarryCapacity { get; init; }
    public float FillSeconds { get; init; }
    public float UnloadSeconds { get; init; }

    /// <summary>True when it can gather <paramref name="good"/>.</summary>
    public bool Gathers(DefinitionId good)
    {
        for (int i = 0; i < Goods.Count; i++)
        {
            if (Goods[i] == good)
            {
                return true;
            }
        }

        return false;
    }
}
