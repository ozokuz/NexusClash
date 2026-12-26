using System;
using System.Collections.Generic;
using System.Linq;

namespace NexusClash.Simulation.Definitions;

/// <summary>
/// The technologies of one Match mode as one Faction has them: those of everybody, without the one its Swap takes the place of, and then its own. A technology goes by its number
/// here, which is the same for everyone who has the match's definitions. What a technology opens is locked by the tree itself (<see cref="BuildRights"/>).
/// </summary>
public sealed class ResearchTree
{
    private readonly Dictionary<DefinitionId, int> _numbers = [];
    private readonly Dictionary<DefinitionId, TechnologySet> _openedBy = [];
    private readonly Dictionary<Type, TechnologySet> _byEffect = [];
    private readonly TechnologySet[] _needs;
    private readonly int?[] _otherWays;

    internal ResearchTree(ResearchRecord research, FactionRecord faction)
    {
        Technologies = [.. research.Technologies, .. faction.Technologies];
        _needs = new TechnologySet[Technologies.Count];
        _otherWays = new int?[Technologies.Count];
        for (int number = 0; number < Technologies.Count; number++)
        {
            TechnologyRecord technology = Technologies[number];
            _numbers[technology.Id] = number;
            All = All.With(number);
            foreach (CardEffect effect in technology.Effects)
            {
                _byEffect[effect.GetType()] = _byEffect.GetValueOrDefault(effect.GetType()).With(number);
                foreach (DefinitionId id in effect is OpenContent open ? open.Content : [])
                {
                    _openedBy[id] = OpenersOf(id).With(number);
                }
            }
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

            // A Swap stands at the fork of what it replaces.
            TechnologyRecord technology = Technologies[number];
            DefinitionId? partner = technology.ForkPartner ?? (technology.Swaps is DefinitionId seat ? research.Technologies.FirstOrDefault(shared => shared.Id == seat)?.ForkPartner : null);
            _otherWays[number] = partner is DefinitionId other ? NumberOf(other) : null;
            Announced = technology.Tier >= research.AnnouncedFromTier || partner != null ? Announced.With(number) : Announced;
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

    /// <summary>The other way at the fork where <paramref name="number"/> is one; null for one that isn't at a fork.</summary>
    public int? OtherWayOf(int number) => _otherWays[number];

    /// <summary>The technologies that open <paramref name="id"/>; none for what is open to everybody.</summary>
    public TechnologySet OpenersOf(DefinitionId id) => _openedBy.GetValueOrDefault(id);

    /// <summary>The technologies that do something of kind <typeparamref name="T"/>.</summary>
    public TechnologySet With<T>()
        where T : CardEffect => _byEffect.GetValueOrDefault(typeof(T));

    /// <summary>What a Side can never learn once the forks have <paramref name="closed"/> to it: those ways, and all that needs one of them, of what is <paramref name="shown"/> to it.</summary>
    public TechnologySet OutOfReach(TechnologySet closed, TechnologySet shown)
    {
        // Each stands after all that it needs, or for a Swap after most of it: again until nothing more is added.
        for (TechnologySet before = default; before != closed;)
        {
            before = closed;
            for (int number = 0; number < Technologies.Count; number++)
            {
                closed = NeedsOf(number, shown).And(closed).IsEmpty ? closed : closed.With(number);
            }
        }

        return closed;
    }

    /// <summary>What closes for good to a Side that begins with <paramref name="number"/>: the other way at its fork and all that needs that one. Nothing when it isn't at a fork, or the other way isn't <paramref name="shown"/> to it.</summary>
    public TechnologySet ClosedBy(int number, TechnologySet shown) =>
        OtherWayOf(number) is int other && shown.Contains(other) ? OutOfReach(default(TechnologySet).With(other), shown).And(shown) : default;

    /// <summary>The closed ways of forks, for a Side that knows <paramref name="known"/>, that a colony can have open: those that do nothing but open something to build or make.</summary>
    public TechnologySet WaysForColony(TechnologySet known, TechnologySet shown)
    {
        TechnologySet ways = default;
        for (int number = 0; number < Technologies.Count; number++)
        {
            if (shown.Contains(number) && !known.Contains(number) && OtherWayOf(number) is int other && known.Contains(other) && Technologies[number].Effects.All(effect => effect is OpenContent))
            {
                ways = ways.With(number);
            }
        }

        return ways;
    }

    /// <summary>What a Side needs to know before <paramref name="number"/>, with Swaps in place of what they replace. One that isn't <paramref name="shown"/> to it asks for nothing, or what needs it could never be reached.</summary>
    public TechnologySet NeedsOf(int number, TechnologySet shown) => _needs[number].And(shown);

    /// <summary>All that <paramref name="known"/> do, in the order of the tree.</summary>
    public IEnumerable<CardEffect> EffectsOf(TechnologySet known)
    {
        for (int number = 0; number < Technologies.Count; number++)
        {
            foreach (CardEffect effect in known.Contains(number) ? Technologies[number].Effects : [])
            {
                yield return effect;
            }
        }
    }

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
