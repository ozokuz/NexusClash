using System.Collections.Generic;
using System.Linq;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Matches;

namespace NexusClash.Simulation.Research;

/// <summary>What one Side has learned, what it studies, and what it means to study next.</summary>
internal sealed partial class SideResearch(ResearchTree tree)
{
    private ulong _known;
    private ulong _heard;
    private CardEffect[] _law = [];
    private bool _isHarmedByStorm;

    /// <summary>Seat by Seat.</summary>
    private readonly ulong[] _seen = new ulong[SideIds.All.Count];

    public ResearchTree Tree => tree;

    /// <summary>The technologies it knows, for good.</summary>
    public TechnologySet Known => new(_known);

    /// <summary>What everybody has heard by name that it studies or knows (<see cref="ResearchTree.Announced"/>).</summary>
    public TechnologySet Heard { get => new(_heard); set => _heard = value.Bits; }

    /// <summary>What it has seen that <paramref name="other"/> uses, and so knows of it by name.</summary>
    public TechnologySet SeenOf(SideId other) => new(_seen[(int)other]);

    public void See(SideId other, TechnologySet used) => _seen[(int)other] |= used.Bits;

    /// <summary>What it studies next, in this order, wherever a crew has nothing to study. Each is neither known nor open.</summary>
    public List<int> Queue { get; } = [];

    /// <summary>What it has begun, in the order it did.</summary>
    public List<Study> Studies { get; } = [];

    /// <summary>All that its technologies do, in the order of the tree, and what the law of the Assembly adds. Filled when one is finished, as rules ask for them all the time.</summary>
    public CardEffect[] Effects { get; private set; } = [];

    /// <summary>The fastest work at an empty Deposit among them, in thousandths; each Worker at one asks for it in every tick.</summary>
    public int EmptyDepositPerMille { get; private set; }

    /// <summary>The most Carts it may have on the road; null for as many as it likes.</summary>
    public int? MostCarts { get; private set; }

    /// <summary>How its Workers take loads along on their way; null while they don't.</summary>
    public CarryAlong? Along { get; private set; }

    /// <summary>How it builds after patterns; null while it doesn't.</summary>
    public StandardPatterns? Patterns { get; private set; }

    /// <summary>What it knows of masters; null while it doesn't.</summary>
    public MasterWorks? Masters { get; private set; }

    /// <summary>True once the Storm that is on has damaged a building of its own.</summary>
    public bool IsHarmedByStorm { get => _isHarmedByStorm; set => _isHarmedByStorm = value; }

    /// <summary>What was last worked out of what the match shows it, and from which facts. No part of the state: it follows from the match.</summary>
    public (int Facts, TechnologySet Shown)? Shown { get; set; }

    public void Learn(int technology)
    {
        _known = Known.With(technology).Bits;
        Queue.Remove(technology);
        Studies.RemoveAll(study => study.Technology == technology);
        Clocks.RemoveAll(clock => clock.Technology == technology);
        CollectEffects();
        KeepCounters();
    }

    public Study? StudyOf(int technology) => Studies.Find(study => study.Technology == technology);

    /// <summary>What the crew of <paramref name="building"/> studies, in the order it was begun; hardly ever more than one.</summary>
    public List<Study> OpenAt(EntityId building)
    {
        List<Study> open = [];
        foreach (Study study in Studies)
        {
            if (study.IsOpen && study.Building == building)
            {
                open.Add(study);
            }
        }

        return open;
    }

    public bool IsOpenAt(EntityId building, int technology) => StudyOf(technology) is { IsOpen: true } study && study.Building == building;

    /// <summary>What it will know one day without another Order: what it knows, studies or has in its queue.</summary>
    public TechnologySet Expected
    {
        get
        {
            TechnologySet expected = Known;
            foreach (Study study in Studies)
            {
                expected = study.IsOpen ? expected.With(study.Technology) : expected;
            }

            foreach (int technology in Queue)
            {
                expected = expected.With(technology);
            }

            return expected;
        }
    }

    public void Walk(IStateWalker walker)
    {
        walker.Walk(ref _known);
        walker.Walk(ref _heard);
        walker.Walk(ref _isHarmedByStorm);
        for (int seat = 0; seat < _seen.Length; seat++)
        {
            walker.Walk(ref _seen[seat]);
        }

        int queued = Queue.Count;
        walker.Walk(ref queued);
        int begun = Studies.Count;
        walker.Walk(ref begun);
        if (walker.IsReading)
        {
            Queue.Clear();
            Queue.AddRange(new int[queued]);
            Studies.Clear();
            for (int i = 0; i < begun; i++)
            {
                Studies.Add(new Study());
            }
        }

        for (int i = 0; i < queued; i++)
        {
            int technology = Queue[i];
            walker.Walk(ref technology);
            Queue[i] = technology;
        }

        foreach (Study study in Studies)
        {
            study.Walk(walker);
        }

        WalkPrices(walker);
        WalkPapers(walker);
        if (walker.IsReading)
        {
            CollectEffects();
        }
    }

    /// <summary>It has <paramref name="law"/> too from now on, until it gets another. No part of its own state: it follows from the law in force.</summary>
    public void LayOn(CardEffect[] law)
    {
        _law = law;
        CollectEffects();
    }

    private void CollectEffects()
    {
        Effects = [.. tree.EffectsOf(Known), .. _law];
        Patterns = Effects.OfType<StandardPatterns>().FirstOrDefault();
        Along = Effects.OfType<CarryAlong>().FirstOrDefault();
        MostCarts = Effects.OfType<LimitCarts>().Select(limit => (int?)limit.Most).Min();
        Masters = Effects.OfType<MasterWorks>().FirstOrDefault();
        EmptyDepositPerMille = Effects.OfType<DigEmptyDeposits>().Select(dig => dig.SpeedPerMille).DefaultIfEmpty().Max();
    }
}
