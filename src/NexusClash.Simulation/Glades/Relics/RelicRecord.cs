using System;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Goods;

namespace NexusClash.Simulation.Glades.Relics;

/// <summary>
/// What makes something out of a Glade a Relic (<see cref="BurdenRecord.Relic"/>): one of a kind, and while it sits in a building of a Side it changes a rule for that Side. A Side may own several, but only the one it put down last works.
/// </summary>
public sealed record RelicRecord
{
    public ValueList<RelicPower> Powers { get; init; } = [];

    /// <summary>How long somebody of another Side stands at the building before they have it, in seconds.</summary>
    public int StealSeconds { get; init; }

    /// <summary>How long somebody of another Side needs to wrap it up where it sits, in seconds; 0 when that is no use. Wrapped up it doesn't work, and its owner isn't told.</summary>
    public int WrapSeconds { get; init; }

    /// <summary>What it is wrapped in, out of the HQ of whoever does it.</summary>
    public GoodAmount? WrapPrice { get; init; }

    /// <summary>What it costs where nobody can steal it but anybody can buy one that is for sale, in Credits.</summary>
    public int SalePrice { get; init; }

    /// <summary>Its power of type <typeparamref name="T"/>; null when it has none.</summary>
    public T? PowerOf<T>()
        where T : RelicPower
    {
        foreach (RelicPower power in Powers)
        {
            if (power is T found)
            {
                return found;
            }
        }

        return null;
    }

    internal void RequireSane(string owner, MatchModeRecord mode)
    {
        if (Powers.Count == 0 || StealSeconds < 0 || WrapSeconds < 0 || WrapPrice is { Amount: < 1 } || SalePrice < 0 || (mode.Glades?.Survey != null && SalePrice == 0))
        {
            throw new ArgumentException($"A Relic of {owner} does nothing, or has a number that makes no sense.");
        }

        foreach (RelicPower power in Powers)
        {
            power.RequireSane(owner, mode);
        }
    }
}

/// <summary>One thing a Relic does for its owner, or to them. Each is a record of its own; what it does is in Match.Relics.cs and the files beside it.</summary>
public abstract record RelicPower
{
    /// <summary>The card it plays, so that the match knows it; null for none.</summary>
    internal virtual CardRecord? Plays => null;

    /// <summary>False when it is about something that a match with <paramref name="economy"/> doesn't have, such as Schemes.</summary>
    internal virtual bool Suits(EconomyRecord economy) => true;

    internal abstract void RequireSane(string owner, MatchModeRecord mode);

    private protected static void Require(bool isSane, string owner)
    {
        if (!isSane)
        {
            throw new ArgumentException($"A power of a Relic of {owner} has a number that makes no sense, or can't work in this mode.");
        }
    }
}

/// <summary>
/// It rings for its owner when a rival's Unit is within <paramref name="Cells"/> cells of its building, whatever hides that. It is as honest the other way: every rival hears it when a fighter of the owner leaves that circle.
/// It rings once in <paramref name="EverySeconds"/> at most, each way.
/// </summary>
/// <param name="LeavingBand">How far beyond its circle somebody still counts as leaving it, in metres.</param>
public sealed record RingForRivals(int Cells, int EverySeconds, float LeavingBand) : RelicPower
{
    internal override void RequireSane(string owner, MatchModeRecord mode) => Require(Cells >= 1 && EverySeconds >= 1 && LeavingBand > 0f, owner);
}

/// <summary>Whoever plays a Scheme on its owner is named at once. A Scheme of the owner's own is named to everybody as well.</summary>
public sealed record NameSchemers : RelicPower
{
    internal override bool Suits(EconomyRecord economy) => economy.Schemes != null;

    internal override void RequireSane(string owner, MatchModeRecord mode) => Require(mode.Economy?.Schemes != null, owner);
}
