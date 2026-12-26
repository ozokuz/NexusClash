using System.Collections.Generic;

namespace NexusClash.Simulation.Definitions;

/// <summary>
/// The technologies of one Match mode as one Faction has them: those of everybody, without the one its Swap takes the place of, and then its own. A technology goes by its number
/// here, which is the same for everyone who has the match's definitions. What a technology opens is locked by the tree itself (<see cref="BuildRights"/>).
/// </summary>
public sealed class ResearchTree
{
    private readonly Dictionary<DefinitionId, int> _numbers = [];
    private readonly TechnologySet[] _needs;

    internal ResearchTree(ResearchRecord research, FactionRecord faction)
    {
        Technologies = [.. research.Technologies, .. faction.Technologies];
        _needs = new TechnologySet[Technologies.Count];
        for (int number = 0; number < Technologies.Count; number++)
        {
            TechnologyRecord technology = Technologies[number];
            _numbers[technology.Id] = number;
            All = All.With(number);
            Announced = technology.Tier >= research.AnnouncedFromTier || technology.ForkPartner != null ? Announced.With(number) : Announced;
        }

        foreach (TechnologyRecord own in faction.Technologies)
        {
            if (own.Swaps is DefinitionId shared && _numbers.TryGetValue(shared, out int number))
            {
                All = All.Without(number);
                _numbers[shared] = _numbers[own.Id];
            }
        }

        for (int number = 0; number < Technologies.Count; number++)
        {
            foreach (DefinitionId need in Technologies[number].Needs)
            {
                _needs[number] = _numbers.TryGetValue(need, out int needed) ? _needs[number].With(needed) : _needs[number];
            }
        }
    }

    /// <summary>Everybody's in the order of the mode, and then the Faction's own. The one that a Swap replaces keeps its number, but isn't in <see cref="All"/>.</summary>
    public ValueList<TechnologyRecord> Technologies { get; }

    /// <summary>Every technology the Faction has.</summary>
    public TechnologySet All { get; }

    /// <summary>Those that everybody hears of by name: one way of a fork, and all from the Tier the mode names.</summary>
    public TechnologySet Announced { get; }

    public TechnologyRecord this[int number] => Technologies[number];

    /// <summary>The number of <paramref name="id"/>, or that of its Swap; null for none of this tree.</summary>
    public int? NumberOf(DefinitionId id) => _numbers.TryGetValue(id, out int number) ? number : null;

    /// <summary>What a Side needs to know before <paramref name="number"/>, with Swaps in place of what they replace. One that isn't <paramref name="shown"/> to it asks for nothing, or what needs it could never be reached.</summary>
    public TechnologySet NeedsOf(int number, TechnologySet shown) => _needs[number].And(shown);

    /// <summary>Those that could do something for a Side with what is in <paramref name="match"/>, whose only Faction is its own. No other is ever shown to it.</summary>
    internal TechnologySet UsefulIn(MatchFacts match)
    {
        TechnologySet useful = default;
        for (int number = 0; number < Technologies.Count; number++)
        {
            foreach (CardEffect effect in All.Contains(number) ? Technologies[number].Effects : [])
            {
                useful = effect.IsOfUse(match) ? useful.With(number) : useful;
            }
        }

        return useful;
    }
}
