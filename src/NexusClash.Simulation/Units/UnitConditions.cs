using System.Collections.Generic;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Matches;

namespace NexusClash.Simulation.Units;

/// <summary>
/// The <see cref="UnitCondition"/>s on a Unit now. It keeps each one that may still count: a weaker one that
/// lasts longer takes over when the stronger one ends. One that another outdoes for its whole time is dropped.
/// </summary>
public sealed class UnitConditions
{
    private readonly List<Entry> _entries = [];

    /// <summary>True while it can't move, attack, work or cast.</summary>
    public bool IsStunned => Has(UnitConditionKind.Stunned);

    /// <summary>True while it can't cast.</summary>
    public bool IsSilenced => Has(UnitConditionKind.Silenced);

    /// <summary>True while it blocks every shot.</summary>
    public bool IsBlocking => Has(UnitConditionKind.BlocksShots);

    /// <summary>True while damage leaves it 1 HP.</summary>
    public bool IsUndying => Has(UnitConditionKind.Undying);

    /// <summary>The only Unit it may attack for now; none without a challenge. That one may be gone: ask the match who still is.</summary>
    internal EntityId Opponent => GiverOf(UnitConditionKind.Challenged);

    /// <summary>The Unit that taunts it now; none when none does.</summary>
    internal EntityId Taunter => GiverOf(UnitConditionKind.Taunted);

    /// <summary>How near enemies must be to have to attack it, in metres; 0 while it taunts nobody.</summary>
    internal float TauntRadius
    {
        get
        {
            float widest = 0f;
            foreach (Entry entry in _entries)
            {
                widest = entry.Kind == UnitConditionKind.Taunting && entry.IsActive ? SimMath.Max(widest, entry.Strength) : widest;
            }

            return widest;
        }
    }

    /// <summary>How far it sees at most, in metres; null when nothing limits that. Of two limits the shorter counts.</summary>
    public float? SightLimit
    {
        get
        {
            float? least = null;
            foreach (Entry entry in _entries)
            {
                least = entry.Kind == UnitConditionKind.SightLimit && entry.IsActive && !(entry.Strength >= least) ? entry.Strength : least;
            }

            return least;
        }
    }

    /// <summary>The damage it can still take before it loses HP.</summary>
    public int Armour
    {
        get
        {
            float most = 0f;
            foreach (Entry entry in _entries)
            {
                most = entry.Kind == UnitConditionKind.Armour && entry.IsActive ? SimMath.Max(most, entry.Strength) : most;
            }

            return (int)most;
        }
    }

    internal float MoveFactor => FactorOf(UnitConditionKind.MoveSpeed) * FactorOf(UnitConditionKind.KnowsTheWay);
    internal float AttackFactor => FactorOf(UnitConditionKind.AttackSpeed);
    internal float DamageDealtFactor => FactorOf(UnitConditionKind.DamageDealt);

    /// <summary>The factor on damage that comes from <paramref name="side"/>, whose mark counts too; null for damage no Side deals.</summary>
    internal float DamageTakenFactor(SideId? side) =>
        FactorOf(UnitConditionKind.DamageTaken) * (side is SideId by ? FactorOf(UnitConditionKind.Marked, (int)by) : 1f);

    /// <summary>True when a factor of <paramref name="kind"/> that is above 1 (or below 1, unless <paramref name="above"/>) counts now, whoever gave it.</summary>
    internal bool HasFactor(UnitConditionKind kind, bool above)
    {
        foreach (Entry entry in _entries)
        {
            if (entry.Kind == kind && entry.IsActive && (above ? entry.Strength > 1f : entry.Strength < 1f))
            {
                return true;
            }
        }

        return false;
    }

    internal bool Has(UnitConditionKind kind)
    {
        foreach (Entry entry in _entries)
        {
            if (entry.Kind == kind && entry.IsActive)
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>Puts <paramref name="condition"/> on the Unit for <paramref name="by"/>.</summary>
    internal void Give(UnitCondition condition, SideId by) => Give(condition, by, after: 0f);

    /// <summary>Moves and attacks faster, then slower for as long again. The tiredness of an earlier burst is over.</summary>
    internal void Overclock(OverclockBurst burst, SideId by)
    {
        _entries.RemoveAll(static entry => entry.IsAftermath);
        Give(new UnitCondition(UnitConditionKind.MoveSpeed, burst.Seconds, burst.MoveFactor), by);
        Give(new UnitCondition(UnitConditionKind.AttackSpeed, burst.Seconds, burst.FireFactor), by);
        Give(new UnitCondition(UnitConditionKind.MoveSpeed, burst.Seconds, burst.TiredFactor), by, after: burst.Seconds);
        Give(new UnitCondition(UnitConditionKind.AttackSpeed, burst.Seconds, burst.TiredFactor), by, after: burst.Seconds);
    }

    /// <summary>Lets it attack only <paramref name="opponent"/> for <paramref name="seconds"/>; an earlier challenge is over.</summary>
    internal void Challenge(EntityId opponent, float seconds)
    {
        EndChallenge();
        _entries.Add(new Entry { Kind = UnitConditionKind.Challenged, By = opponent.Value, Strength = 1f, SecondsLeft = seconds });
    }

    /// <summary>Makes it attack <paramref name="taunter"/> for <paramref name="seconds"/>, and nobody that taunted it before.</summary>
    internal void Taunt(EntityId taunter, float seconds)
    {
        _entries.RemoveAll(static entry => entry.Kind == UnitConditionKind.Taunted);
        _entries.Add(new Entry { Kind = UnitConditionKind.Taunted, By = taunter.Value, Strength = 1f, SecondsLeft = seconds });
    }

    internal void EndChallenge() => _entries.RemoveAll(static entry => entry.Kind == UnitConditionKind.Challenged);

    /// <summary>Its strike would kill it now: true when it lives through that, which it does once.</summary>
    internal bool SurviveStrike() => _entries.RemoveAll(static entry => entry.Kind == UnitConditionKind.SurvivesStrike && entry.IsActive) > 0;

    /// <summary>Takes all its armour away.</summary>
    internal void DropArmour() => _entries.RemoveAll(static entry => entry.Kind == UnitConditionKind.Armour);

    /// <summary>Takes <paramref name="damage"/> off the armour, which it uses up; returns what is left for the HP.</summary>
    internal int Absorb(int damage)
    {
        int absorbed = SimMath.Min(damage, Armour);
        if (absorbed <= 0)
        {
            return damage;
        }

        for (int i = _entries.Count - 1; i >= 0; i--)
        {
            Entry entry = _entries[i];
            if (entry.Kind != UnitConditionKind.Armour)
            {
                continue;
            }

            entry.Strength -= absorbed;
            _entries[i] = entry;
            if (entry.Strength < 1f)
            {
                _entries.RemoveAt(i);
            }
        }

        return damage - absorbed;
    }

    internal void Tick(float seconds)
    {
        for (int i = _entries.Count - 1; i >= 0; i--)
        {
            Entry entry = _entries[i];
            if (entry.After > 0f)
            {
                entry.After = SimMath.Max(0f, entry.After - seconds);
            }
            else
            {
                entry.SecondsLeft -= seconds;
            }

            _entries[i] = entry;
            if (entry.SecondsLeft <= 0f)
            {
                _entries.RemoveAt(i);
            }
        }
    }

    internal void Walk(IStateWalker walker)
    {
        int count = _entries.Count;
        walker.Walk(ref count);
        if (walker.IsReading)
        {
            _entries.Clear();
        }

        for (int i = 0; i < count; i++)
        {
            Entry entry = walker.IsReading ? default : _entries[i];
            int kind = (int)entry.Kind;
            walker.Walk(ref kind);
            entry.Kind = (UnitConditionKind)kind;
            walker.Walk(ref entry.By);
            walker.Walk(ref entry.Strength);
            walker.Walk(ref entry.After);
            walker.Walk(ref entry.SecondsLeft);
            walker.Walk(ref entry.IsAftermath);
            if (walker.IsReading)
            {
                _entries.Add(entry);
            }
        }
    }

    private EntityId GiverOf(UnitConditionKind kind)
    {
        foreach (Entry entry in _entries)
        {
            if (entry.Kind == kind && entry.IsActive)
            {
                return new EntityId(entry.By);
            }
        }

        return EntityId.None;
    }

    private void Give(UnitCondition condition, SideId by, float after)
    {
        Entry given = new()
        {
            Kind = condition.Kind,
            By = condition.Kind == UnitConditionKind.Marked ? (int)by : 0,
            Strength = condition.Strength,
            After = after,
            SecondsLeft = condition.Seconds,
            IsAftermath = after > 0f,
        };
        foreach (Entry entry in _entries)
        {
            if (entry.Outdoes(given))
            {
                return;
            }
        }

        _entries.RemoveAll(entry => given.Outdoes(entry));
        _entries.Add(given);
    }

    /// <summary>The strongest factor that helps times the strongest that hurts.</summary>
    private float FactorOf(UnitConditionKind kind, int by = 0)
    {
        float above = 1f;
        float below = 1f;
        foreach (Entry entry in _entries)
        {
            if (entry.Kind == kind && entry.By == by && entry.IsActive)
            {
                above = SimMath.Max(above, entry.Strength);
                below = SimMath.Min(below, entry.Strength);
            }
        }

        return above * below;
    }

    /// <summary>One condition with the time it has left, or the time until it starts.</summary>
    private struct Entry
    {
        public UnitConditionKind Kind;

        /// <summary>The Side whose mark it is, or the Unit a challenge is with or a taunt is from; 0 for any other kind, whoever gave it.</summary>
        public int By;
        public float Strength;
        public float After;
        public float SecondsLeft;
        public bool IsAftermath;

        public readonly bool IsActive => After <= 0f;

        /// <summary>True when <paramref name="other"/> of the same kind never counts while this one is there.</summary>
        public readonly bool Outdoes(Entry other)
        {
            if (Kind != other.Kind || By != other.By || After > other.After || After + SecondsLeft < other.After + other.SecondsLeft)
            {
                return false;
            }

            if (Kind == UnitConditionKind.SightLimit)
            {
                return Strength <= other.Strength;
            }

            bool isFactor = Kind is not (UnitConditionKind.Armour or UnitConditionKind.Stunned or UnitConditionKind.Silenced or UnitConditionKind.BlocksShots or UnitConditionKind.Undying
                or UnitConditionKind.SurvivesStrike or UnitConditionKind.Enlarged or UnitConditionKind.Taunting);
            return isFactor && other.Strength < 1f ? Strength <= other.Strength : Strength >= other.Strength;
        }
    }
}
