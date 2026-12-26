using System.Collections.Generic;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Matches;

namespace NexusClash.Simulation.Research;

/// <summary>What a Side has written down of its technologies.</summary>
internal sealed partial class SideResearch
{
    private ulong _written;

    /// <summary>The technologies it has ever written a paper on. A paper doesn't say who wrote it, so it learns nothing from any on those: it could be its own.</summary>
    public TechnologySet Written => new(_written);

    /// <summary>How much of each technology the last copy tells that it made of its notes.</summary>
    private readonly float[] _copied = new float[tree.Technologies.Count];

    /// <summary>The same for the copy that lies in its Archive Vault; 0 without one.</summary>
    private readonly float[] _kept = new float[tree.Technologies.Count];
    private float _banked;

    /// <summary>What its Archive Vault keeps of what was learned while nobody had chosen what to study.</summary>
    public float Banked { get => _banked; set => _banked = value; }

    public float KeptOf(int technology) => _kept[technology];

    /// <summary>True when it has a later copy of its notes on <paramref name="technology"/> than its Archive Vault.</summary>
    public bool HasLaterCopy(int technology) => _copied[technology] > _kept[technology];

    /// <summary>It has copied its notes on <paramref name="technology"/>.</summary>
    public void NoteCopied(int technology)
    {
        _written = Written.With(technology).Bits;
        _copied[technology] = StudyOf(technology)?.Knowledge ?? 0f;
    }

    /// <summary>The last copy on <paramref name="technology"/> lies in its Archive Vault now, or none does.</summary>
    public void Keep(int technology, bool isThere) => _kept[technology] = isThere ? _copied[technology] : 0f;

    /// <summary>Its Archive Vault is gone, and with it all that was in there.</summary>
    public void LoseArchive()
    {
        System.Array.Clear(_kept);
        _banked = 0f;
    }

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
        walker.Walk(ref _banked);
        for (int number = 0; number < _copied.Length; number++)
        {
            if (Written.Contains(number))
            {
                walker.Walk(ref _copied[number]);
                walker.Walk(ref _kept[number]);
            }
            else if (walker.IsReading)
            {
                (_copied[number], _kept[number]) = (0f, 0f);
            }
        }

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
