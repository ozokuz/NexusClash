using System.Collections.Generic;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Matches;

namespace NexusClash.Simulation.Research;

/// <summary>What a Side has written down of its technologies.</summary>
internal sealed partial class SideResearch
{
    private ulong _written;

    /// <summary>The technologies it has ever written a paper on. A paper doesn't say who wrote it, so it learns nothing from any on those: it could be its own.</summary>
    public TechnologySet Written { get => new(_written); set => _written = value.Bits; }

    /// <summary>What its people are copying; a building has one such at most.</summary>
    public List<PaperCopy> Copies { get; } = [];

    /// <summary>What those who study in <paramref name="building"/> are copying; null for nothing.</summary>
    public PaperCopy? CopyAt(EntityId building)
    {
        foreach (PaperCopy copy in Copies)
        {
            if (copy.Building == building)
            {
                return copy;
            }
        }

        return null;
    }

    private void WalkPapers(IStateWalker walker)
    {
        walker.Walk(ref _written);
        int copies = Copies.Count;
        walker.Walk(ref copies);
        if (walker.IsReading)
        {
            Copies.Clear();
        }

        for (int i = 0; i < copies; i++)
        {
            if (walker.IsReading)
            {
                Copies.Add(new PaperCopy());
            }

            Copies[i].Walk(walker);
        }
    }
}

/// <summary>A paper that is being copied, and how far that is.</summary>
internal sealed class PaperCopy
{
    private int _building;
    private int _technology;
    private float _seconds;

    public EntityId Building { get => new(_building); init => _building = value.Value; }

    /// <summary>The number of the technology in its Side's tree.</summary>
    public int Technology { get => _technology; init => _technology = value; }

    /// <summary>The seconds of a whole crew it has taken so far.</summary>
    public float Seconds { get => _seconds; set => _seconds = value; }

    public void Walk(IStateWalker walker)
    {
        walker.Walk(ref _building);
        walker.Walk(ref _technology);
        walker.Walk(ref _seconds);
    }
}
