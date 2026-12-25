using System.Collections.Generic;
using NexusClash.Simulation.Goods;

namespace NexusClash.Simulation.Definitions;

/// <summary>
/// The field of a factory that uses the ground, such as a Farm. Harvests tire it, and a tired one gives less until it has
/// rested. It rests in any time that no cycle runs: paused, without a crew or without its inputs.
/// </summary>
public sealed record FieldRecord
{
    /// <summary>How many cycles without a rest make it tired.</summary>
    public int CyclesUntilTired { get; init; }

    /// <summary>How long a tired field has to rest before it gives everything again.</summary>
    public float RestSeconds { get; init; }

    /// <summary>The share of each output a tired field gives, rounded down to one at least.</summary>
    public float TiredOutput { get; init; }

    /// <summary>What a tired field gives of <paramref name="outputs"/>.</summary>
    public GoodAmounts TiredHarvestOf(GoodAmounts outputs)
    {
        List<GoodAmount> harvest = new(outputs.Count);
        foreach (GoodAmount output in outputs)
        {
            harvest.Add(new GoodAmount(output.Good, SimMath.Max(1, (int)SimMath.Floor(output.Amount * TiredOutput))));
        }

        return [.. harvest];
    }
}
