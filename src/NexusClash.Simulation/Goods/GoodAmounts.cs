using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.CompilerServices;
using NexusClash.Simulation.Definitions;

namespace NexusClash.Simulation.Goods;

/// <summary>
/// Immutable amounts of any number of Goods, each named by its definition id: a cost, a Stockpile
/// or a shortage. A Good it does not list counts as 0, and equality ignores the order they are
/// listed in. Build one with a collection expression: amounts of the same Good add up, and Goods
/// that come to 0 are left out.
/// </summary>
[CollectionBuilder(typeof(GoodAmounts), nameof(Create))]
public readonly struct GoodAmounts : IEquatable<GoodAmounts>, IReadOnlyList<GoodAmount>
{
    /// <summary>One entry per Good, none of them 0; null when empty.</summary>
    private readonly GoodAmount[]? _entries;

    private GoodAmounts(GoodAmount[] entries)
    {
        _entries = entries;
    }

    public int Count => Entries.Length;

    public bool IsEmpty => Count == 0;

    /// <summary>How many Goods these are together.</summary>
    public int Total
    {
        get
        {
            int total = 0;
            foreach (GoodAmount entry in Entries)
            {
                total += entry.Amount;
            }

            return total;
        }
    }

    /// <summary>The entry at <paramref name="index"/>, in the order the Goods were listed.</summary>
    public GoodAmount this[int index] => Entries[index];

    /// <summary>How much of <paramref name="good"/> there is; 0 when it is not listed.</summary>
    public int this[DefinitionId good]
    {
        get
        {
            foreach (GoodAmount entry in Entries)
            {
                if (entry.Good == good)
                {
                    return entry.Amount;
                }
            }

            return 0;
        }
    }

    private ReadOnlySpan<GoodAmount> Entries => _entries;

    public static GoodAmounts Create(ReadOnlySpan<GoodAmount> amounts)
    {
        List<GoodAmount> entries = new(amounts.Length);
        foreach (GoodAmount amount in amounts)
        {
            int index = entries.FindIndex(e => e.Good == amount.Good);
            if (index < 0)
            {
                entries.Add(amount);
            }
            else
            {
                entries[index] = entries[index] with { Amount = entries[index].Amount + amount.Amount };
            }
        }

        entries.RemoveAll(e => e.Amount == 0);
        return entries.Count == 0 ? default : new GoodAmounts([.. entries]);
    }

    /// <summary>True when these amounts hold at least <paramref name="cost"/> of every Good.</summary>
    public bool Covers(GoodAmounts cost)
    {
        foreach (GoodAmount entry in cost)
        {
            if (this[entry.Good] < entry.Amount)
            {
                return false;
            }
        }

        return true;
    }

    public bool Equals(GoodAmounts other)
    {
        if (Count != other.Count)
        {
            return false;
        }

        foreach (GoodAmount entry in Entries)
        {
            if (other[entry.Good] != entry.Amount)
            {
                return false;
            }
        }

        return true;
    }

    /// <summary>Every amount <paramref name="times"/> over.</summary>
    public GoodAmounts Times(int times)
    {
        if (times == 1)
        {
            return this;
        }

        var product = new GoodAmount[Count];
        for (int i = 0; i < product.Length; i++)
        {
            product[i] = Entries[i] with { Amount = Entries[i].Amount * times };
        }

        return [.. product];
    }

    /// <summary>Every amount times <paramref name="multiplier"/>, rounded down.</summary>
    public GoodAmounts Scaled(float multiplier)
    {
        var scaled = new GoodAmount[Count];
        for (int i = 0; i < scaled.Length; i++)
        {
            // Ignores float noise just below a whole number.
            scaled[i] = Entries[i] with { Amount = (int)SimMath.Floor((Entries[i].Amount * (double)multiplier) + 1e-4) };
        }

        return [.. scaled];
    }

    /// <summary>These without <paramref name="amount"/> of <paramref name="good"/>.</summary>
    public GoodAmounts Less(DefinitionId good, int amount)
    {
        var rest = new GoodAmount[Count];
        for (int i = 0; i < rest.Length; i++)
        {
            GoodAmount entry = Entries[i];
            rest[i] = entry.Good == good ? entry with { Amount = SimMath.Max(0, entry.Amount - amount) } : entry;
        }

        return [.. rest];
    }

    /// <summary>These and <paramref name="amount"/> of <paramref name="good"/>, at the end when there was none.</summary>
    public GoodAmounts Plus(DefinitionId good, int amount) =>
        this[good] > 0 ? [.. this.Select(entry => entry.Good == good ? entry with { Amount = entry.Amount + amount } : entry)] : [.. this.Where(entry => entry.Good != good), new GoodAmount(good, amount)];

    public override bool Equals(object? obj) => obj is GoodAmounts other && Equals(other);

    public override int GetHashCode()
    {
        // A sum, so that the order of the entries does not matter.
        int hash = 0;
        foreach (GoodAmount entry in Entries)
        {
            hash = unchecked(hash + entry.GetHashCode());
        }

        return hash;
    }

    public override string ToString() => IsEmpty ? "nothing" : string.Join(", ", _entries!);

    /// <summary>The Goods listed, without allocating.</summary>
    public ReadOnlySpan<GoodAmount>.Enumerator GetEnumerator() => Entries.GetEnumerator();

    IEnumerator<GoodAmount> IEnumerable<GoodAmount>.GetEnumerator() => ((IEnumerable<GoodAmount>)(_entries ?? [])).GetEnumerator();

    IEnumerator IEnumerable.GetEnumerator() => (_entries ?? []).GetEnumerator();

    public static bool operator ==(GoodAmounts left, GoodAmounts right) => left.Equals(right);

    public static bool operator !=(GoodAmounts left, GoodAmounts right) => !left.Equals(right);
}
