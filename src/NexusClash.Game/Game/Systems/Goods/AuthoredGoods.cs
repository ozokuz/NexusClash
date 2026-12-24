using System.Collections.Generic;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Goods;

namespace NexusClash.Systems.Goods;

/// <summary>
/// Converts how Resources name Goods, by the id their <see cref="GoodDefinition"/> authors, into the
/// simulation's ids and amounts. The match definitions refuse an id that no Good has.
/// </summary>
public static class AuthoredGoods
{
    /// <summary>The amounts an authored dictionary of Good id to amount lists.</summary>
    public static GoodAmounts ToAmounts(Godot.Collections.Dictionary<string, int> authored)
    {
        List<GoodAmount> amounts = new(authored.Count);
        foreach ((string good, int amount) in authored)
        {
            amounts.Add(new GoodAmount(new DefinitionId(good), amount));
        }

        return [.. amounts];
    }

    /// <summary>The Good an authored id names; null when the field is left empty.</summary>
    public static DefinitionId? ToOptionalId(string authored) => string.IsNullOrEmpty(authored) ? null : new DefinitionId(authored);
}
