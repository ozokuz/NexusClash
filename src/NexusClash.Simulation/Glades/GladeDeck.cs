using System.Collections.Generic;
using System.Linq;
using NexusClash.Simulation.Definitions;

namespace NexusClash.Simulation.Glades;

/// <summary>What can be inside the Glades of one danger, drawn without putting anything back until everything was used. Of those with one <see cref="GladeRecord.Centre"/> only one is in the deck at a time.</summary>
internal sealed class GladeDeck(IReadOnlyList<GladeRecord> all, MatchRandom random)
{
    private readonly Queue<DefinitionId> _left = new();
    private readonly DefinitionId[][] _centres = [.. all.GroupBy(glade => glade.Centre ?? glade.Id).Select(centre => centre.Select(glade => glade.Id).ToArray())];

    public bool IsEmpty => all.Count == 0;

    public DefinitionId Draw()
    {
        if (_left.Count == 0)
        {
            foreach (DefinitionId each in Shuffled([.. _centres.Select(centre => centre.Length == 1 ? centre[0] : centre[random.Next(0, centre.Length)])], random))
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
