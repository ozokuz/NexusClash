using System;
using NexusClash.Data;
using NexusClash.Simulation.Goods;
using NexusClash.Systems.Goods;

namespace NexusClash.Ui.Kit;

/// <summary>
/// What a tooltip shows. Every part is optional; empty parts are hidden.
/// Layout: [Title ............ Hotkey badge] / Body / cost row / what paying it does / red Warning.
/// Ported 1:1 from Unity's TooltipContent.
/// </summary>
public sealed class TooltipContent : IEquatable<TooltipContent>
{
    public string? Title;
    public string? Hotkey;
    public string? Body;
    public GoodAmounts? Cost;
    public GoodAmounts? Available;

    /// <summary>What it costs in Credits, in words; null for nothing.</summary>
    public string? Credits;

    /// <summary>What paying the cost would do to one's own Side by its Faction's rules (<see cref="NexusClash.Match.MatchController.DescribePurchase"/>).</summary>
    public string? CostEffect;

    /// <summary>The Goods of the match the cost is from; null for the shipped ones.</summary>
    public MatchGoods? Goods;
    public string? Warning;

    public bool IsEmpty =>
        string.IsNullOrEmpty(Title)
        && string.IsNullOrEmpty(Hotkey)
        && string.IsNullOrEmpty(Body)
        && !HasCost
        && string.IsNullOrEmpty(Warning);

    public bool HasCost =>
        Cost is { IsEmpty: false };

    public bool Equals(TooltipContent? other)
    {
        if (other == null)
        {
            return false;
        }

        return Title == other.Title
            && Hotkey == other.Hotkey
            && Body == other.Body
            && Nullable.Equals(Cost, other.Cost)
            && Nullable.Equals(Available, other.Available)
            && ReferenceEquals(Goods, other.Goods)
            && Credits == other.Credits
            && CostEffect == other.CostEffect
            && Warning == other.Warning;
    }

    public override bool Equals(object? obj) => Equals(obj as TooltipContent);

    public override int GetHashCode() => (Title, Hotkey, Body, Warning).GetHashCode();
}
