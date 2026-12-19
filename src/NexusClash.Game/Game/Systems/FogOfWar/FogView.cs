using System;
using System.Collections.Generic;
using System.Linq;
using NexusClash.Match;
using NexusClash.Simulation;

namespace NexusClash.Systems.FogOfWar;

/// <summary>
/// What a Spectator's Fog of war shows: the whole Map (<see cref="FullReveal"/>) or what a set
/// of Sides sees together, such as one Side or a Team. Compares by its Sides.
/// </summary>
public sealed class FogView : IEquatable<FogView>
{
    private readonly SideId[] _sides;

    private FogView(SideId[] sides)
    {
        this._sides = sides;
    }

    /// <summary>The whole Map, with every Robot and building shown.</summary>
    public static FogView FullReveal { get; } = new([]);

    /// <summary>What <paramref name="sides"/> see together.</summary>
    public static FogView Of(params SideId[] sides)
    {
        ArgumentNullException.ThrowIfNull(sides);
        if (sides.Length == 0)
        {
            throw new ArgumentException("A Side view needs at least one Side.", nameof(sides));
        }

        return new FogView([.. sides.Distinct().Order()]);
    }

    /// <summary>
    /// The views a Spectator can switch between in <paramref name="format"/>: full reveal, then
    /// each Team of more than one Side (2v2), then each Side.
    /// </summary>
    public static IReadOnlyList<FogView> ChoicesFor(MatchFormat format)
    {
        IReadOnlyList<SideId> matchSides = MatchFormats.Sides(format);
        List<FogView> choices = [FullReveal];
        foreach (SideId side in matchSides)
        {
            IReadOnlyList<SideId> team = MatchFormats.AlliesOf(format, side);
            if (team.Count > 1 && team[0] == side)
            {
                choices.Add(Of([.. team]));
            }
        }

        foreach (SideId side in matchSides)
        {
            choices.Add(Of(side));
        }

        return choices;
    }

    /// <summary>True for <see cref="FullReveal"/>.</summary>
    public bool IsFullReveal => _sides.Length == 0;

    /// <summary>The Sides whose sight this view shows; empty for <see cref="FullReveal"/>.</summary>
    public IReadOnlyList<SideId> Sides => _sides;

    /// <summary>The name shown in the fog switcher: "Full reveal" or the Sides' names.</summary>
    public string Name => IsFullReveal ? "Full reveal" : string.Join(" + ", _sides.Select(SideNames.Of));

    public bool Equals(FogView? other) => other != null && _sides.SequenceEqual(other._sides);

    public override bool Equals(object? obj) => Equals(obj as FogView);

    public override int GetHashCode()
    {
        HashCode hash = new();
        foreach (SideId side in _sides)
        {
            hash.Add(side);
        }

        return hash.ToHashCode();
    }

    public override string ToString() => Name;
}
