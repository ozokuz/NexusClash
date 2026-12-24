using System;
using System.Collections.Generic;
using NexusClash.Simulation;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Goods;
using NexusClash.Systems.Goods;

namespace NexusClash.Data;

/// <summary>
/// The stable definition id of each Good, used when Resources are
/// converted to simulation definition records. Ids are written out here, not derived from enum
/// names, so renaming an enum member never changes an id.
/// </summary>
public static class DefinitionIds
{
    public static DefinitionId Of(GoodType good) => new(good switch
    {
        GoodType.Wood => "wood",
        GoodType.Ore => "ore",
        GoodType.Crystal => "crystal",
        GoodType.Metal => "metal",
        GoodType.Ammo => "ammo",
        _ => throw new ArgumentOutOfRangeException(nameof(good), good, null),
    });

    public static DefinitionId Of(RawResourceType resource) => Of(resource.ToGoodType());

    /// <summary>The non-zero amounts in <paramref name="amounts"/>, in Good order.</summary>
    public static ValueList<GoodAmount> AmountsOf(GoodAmounts amounts)
    {
        List<GoodAmount> result = new(5);
        foreach (GoodType good in Enum.GetValues<GoodType>())
        {
            int amount = amounts.Get(good);
            if (amount != 0)
            {
                result.Add(new GoodAmount(Of(good), amount));
            }
        }

        return ValueList.Create<GoodAmount>([.. result]);
    }
}
