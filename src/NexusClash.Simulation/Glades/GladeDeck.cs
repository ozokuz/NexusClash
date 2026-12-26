using System.Collections.Generic;
using NexusClash.Simulation.Definitions;

namespace NexusClash.Simulation.Glades;

/// <summary>What can be inside the Glades of one danger, drawn without putting anything back until everything was used.</summary>
internal sealed class GladeDeck(IReadOnlyList<DefinitionId> all, MatchRandom random)
{
    private readonly Queue<DefinitionId> _left = new();

    public bool IsEmpty => all.Count == 0;

    public DefinitionId Draw()
    {
        if (_left.Count == 0)
        {
            foreach (DefinitionId each in Shuffled(all, random))
            {
                _left.Enqueue(each);
            }
        }

        return _left.Dequeue();
    }

    public static DefinitionId[] Shuffled(IReadOnlyList<DefinitionId> all, MatchRandom random)
    {
        DefinitionId[] shuffled = [.. all];
        for (int i = shuffled.Length - 1; i > 0; i--)
        {
            int other = random.Next(0, i + 1);
            (shuffled[i], shuffled[other]) = (shuffled[other], shuffled[i]);
        }

        return shuffled;
    }
}
